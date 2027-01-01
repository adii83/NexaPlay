use super::windows;
#[cfg(test)]
mod tests;
use serde::{Deserialize, Serialize};
use std::{
    io::{self, ErrorKind::InvalidData},
    os::windows::io::OwnedHandle,
    time::Duration,
};
use tokio::{
    io::{AsyncReadExt, AsyncWriteExt},
    net::windows::named_pipe::{ClientOptions, ServerOptions},
    time::{sleep, timeout},
};

const LIMIT: Duration = Duration::from_secs(6);
const VERSION: u8 = 1;
#[derive(Debug, PartialEq, Serialize, Deserialize)]
#[serde(tag = "kind", deny_unknown_fields)]
enum Frame {
    Hello { version: u8, challenge: [u8; 32] },
    Ready { challenge: [u8; 32] },
    CheckElevation {},
    Progress { percent: u8 },
    Finish {},
    Cancel {},
    Result { cancelled: bool, elevated: bool },
}
async fn receive(pipe: &mut (impl AsyncReadExt + Unpin)) -> io::Result<Frame> {
    let mut bytes = [0; 1024];
    let n = pipe.read_u16().await? as usize;
    let data = bytes.get_mut(..n).ok_or(InvalidData)?;
    pipe.read_exact(data).await?;
    serde_json::from_slice(data).map_err(|_| InvalidData.into())
}
async fn send(pipe: &mut (impl AsyncWriteExt + Unpin), msg: Frame) -> io::Result<()> {
    let bytes = serde_json::to_vec(&msg)?;
    if bytes.len() > 1024 {
        return Err(InvalidData.into());
    }
    pipe.write_u16(bytes.len() as u16).await?;
    pipe.write_all(&bytes).await
}
async fn expect(pipe: &mut (impl AsyncReadExt + Unpin), msg: Frame) -> io::Result<()> {
    if receive(pipe).await? != msg {
        return Err(InvalidData.into());
    }
    Ok(())
}
fn random() -> io::Result<[u8; 32]> {
    let mut bytes = [0; 32];
    getrandom::fill(&mut bytes).map_err(|_| io::Error::other("random unavailable"))?;
    Ok(bytes)
}
fn name(id: &str) -> io::Result<String> {
    if id.len() != 64 || !id.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err(InvalidData.into());
    }
    Ok(format!(r"\\.\pipe\nexaplay-migration-{id}"))
}
async fn wait_exit(p: &OwnedHandle) -> io::Result<()> {
    while !windows::exited(p)? {
        sleep(Duration::from_millis(20)).await;
    }
    Ok(())
}
async fn serve(
    pipe: &mut (impl AsyncReadExt + AsyncWriteExt + Unpin),
    elevated: bool,
) -> io::Result<()> {
    let Frame::Hello {
        version: VERSION,
        challenge,
    } = receive(pipe).await?
    else {
        return Err(InvalidData.into());
    };
    send(pipe, Frame::Ready { challenge }).await?;
    expect(pipe, Frame::CheckElevation {}).await?;
    let actual = windows::elevated()?;
    if actual != elevated {
        return Err(io::ErrorKind::PermissionDenied.into());
    }
    send(pipe, Frame::Progress { percent: 50 }).await?;
    let cancelled = match receive(pipe).await? {
        Frame::Finish {} => false,
        Frame::Cancel {} => true,
        _ => return Err(InvalidData.into()),
    };
    send(
        pipe,
        Frame::Result {
            cancelled,
            elevated: actual,
        },
    )
    .await
}
async fn child(id: &str, pid: &str, birth: &str, elevated: bool) -> io::Result<()> {
    if windows::elevated()? != elevated {
        return Err(io::ErrorKind::PermissionDenied.into());
    }
    // SECURITY_ANONYMOUS prevents the server from impersonating an elevated client.
    let mut pipe = ClientOptions::new().security_qos_flags(0).open(name(id)?)?;
    let parent = windows::parent(
        &pipe,
        pid.parse().map_err(|_| InvalidData)?,
        birth.parse().map_err(|_| InvalidData)?,
    )?;
    watch(&parent, &mut pipe, elevated).await
}
async fn watch(
    parent: &OwnedHandle,
    pipe: &mut (impl AsyncReadExt + AsyncWriteExt + Unpin),
    elevated: bool,
) -> io::Result<()> {
    tokio::select! {
        biased;
        _=wait_exit(parent)=>Err(io::ErrorKind::ConnectionAborted.into()),
        outcome=serve(pipe,elevated)=>outcome
    }
}
async fn parent(elevated: bool, cancelled: bool) -> io::Result<()> {
    if windows::elevated()? {
        return Err(io::ErrorKind::PermissionDenied.into());
    }
    let id = random()?.map(|b| format!("{b:02x}")).concat();
    let mut pipe = ServerOptions::new()
        .first_pipe_instance(true)
        .max_instances(1)
        .reject_remote_clients(true)
        .create(name(&id)?)?;
    let args = format!(
        "{} {id} {} {}",
        if elevated { "--child" } else { "--local-child" },
        std::process::id(),
        windows::birth()?
    );
    let proc = if elevated {
        windows::launch(&args)?
    } else {
        use std::os::windows::process::CommandExt;
        std::process::Command::new(std::env::current_exe()?)
            .args(args.split_ascii_whitespace())
            .creation_flags(0x08000000)
            .spawn()?
            .into()
    };
    // Do not start the IPC deadline while Windows is still asking for consent.
    timeout(LIMIT, async {
        tokio::select! {
            r=pipe.connect()=>r?,
            _=wait_exit(&proc)=>return Err(io::ErrorKind::ConnectionAborted.into())
        }
        windows::client(&pipe, &proc)?;
        let challenge = random()?;
        send(
            &mut pipe,
            Frame::Hello {
                version: VERSION,
                challenge,
            },
        )
        .await?;
        expect(&mut pipe, Frame::Ready { challenge }).await?;
        send(&mut pipe, Frame::CheckElevation {}).await?;
        expect(&mut pipe, Frame::Progress { percent: 50 }).await?;
        println!("progress=50");
        send(
            &mut pipe,
            if cancelled {
                Frame::Cancel {}
            } else {
                Frame::Finish {}
            },
        )
        .await?;
        expect(
            &mut pipe,
            Frame::Result {
                cancelled,
                elevated,
            },
        )
        .await?;
        wait_exit(&proc).await?;
        if windows::exit_code(&proc)? != 0 {
            return Err(InvalidData.into());
        }
        println!("elevated={elevated} cancelled={cancelled}");
        Ok(())
    })
    .await?
}
pub async fn run() -> io::Result<()> {
    let args = std::env::args().skip(1).collect::<Vec<_>>();
    match args.as_slice() {
        [mode] if matches!(mode.as_str(), "--probe" | "--local" | "--cancel") => {
            parent(mode == "--probe", mode == "--cancel").await
        }
        [mode, id, pid, birth] if matches!(mode.as_str(), "--child" | "--local-child") => {
            timeout(LIMIT, child(id, pid, birth, mode == "--child")).await?
        }
        _ => Err(InvalidData.into()),
    }
}
