//! One-shot, unprivileged protocol for the fixture helper. The caller supplies private
//! inherited pipes, not a listening socket. No filenames or actions from the WebView.
use super::*;
use std::io::{BufRead, Write};
use std::sync::mpsc;
#[derive(Deserialize)]
#[serde(tag = "kind", deny_unknown_fields)]
enum Request {
    Hello { version: u8, nonce: String },
    Probe { nonce: String },
    Cancel {},
    Finish {},
}
fn frame(input: &mut impl BufRead) -> Result<Request> {
    let mut bytes = Vec::new();
    io::Read::take(input, 1025).read_until(b'\n', &mut bytes)?;
    if bytes.len() > 1024 || bytes.last() != Some(&b'\n') {
        return Err(Error::Invalid);
    }
    serde_json::from_slice(&bytes).map_err(|_| Error::Invalid)
}
pub fn serve(
    input: impl BufRead + Send + 'static,
    mut output: impl Write,
    profile: &MigrationProfile,
    limit: Duration,
) -> Result<()> {
    let (tx, rx) = mpsc::sync_channel(1);
    std::thread::spawn(move || {
        let mut input = input;
        while let Ok(msg) = frame(&mut input) {
            if tx.send(msg).is_err() {
                break;
            }
        }
    });
    let start = Instant::now();
    let receive = || {
        rx.recv_timeout(limit.saturating_sub(start.elapsed()))
            .map_err(|e| match e {
                mpsc::RecvTimeoutError::Timeout => Error::Timeout,
                mpsc::RecvTimeoutError::Disconnected => Error::Cancelled,
            })
    };
    let Request::Hello { version: 1, nonce } = receive()? else {
        return Err(Error::Invalid);
    };
    if nonce.len() != 64 || !nonce.bytes().all(|b| b.is_ascii_hexdigit()) {
        return Err(Error::Invalid);
    }
    writeln!(
        output,
        "{}",
        serde_json::json!({"ready":nonce,"pid":std::process::id()})
    )?;
    output.flush()?;
    match receive()? {
        Request::Probe { nonce: echo } if nonce == echo => (),
        _ => return Err(Error::Invalid),
    }
    let _lease = Lease::acquire(profile.root(), &CancellationToken::new(), Duration::ZERO)?;
    writeln!(output, "{}", serde_json::json!({"progress":50}))?;
    output.flush()?;
    let result = match receive()? {
        Request::Cancel {} => "cancelled",
        Request::Finish {} => "ok",
        _ => return Err(Error::Invalid),
    };
    writeln!(output, "{}", serde_json::json!({"result":result}))?;
    output.flush()?;
    Ok(())
}
