//! Download to an isolated directory. The UI has no installer launch command.
use super::*;
use reqwest::{Client, redirect};
use sha2::{Digest, Sha256};
use std::time::Duration;
use tokio::io::AsyncWriteExt;
use tokio_util::sync::CancellationToken;
const MAX: u64 = 512 << 20;
fn hex(hash: Sha256) -> String {
    hash.finalize().iter().map(|b| format!("{b:02x}")).collect()
}

#[derive(Debug)]
pub struct Staged {
    dir: tempfile::TempDir,
    hash: String,
}
impl Staged {
    pub fn file(&self) -> PathBuf {
        self.dir.path().join("setup.exe")
    }
    pub fn verify(&self) -> io::Result<()> {
        let path = self.file();
        if !fs::symlink_metadata(&path)?.is_file() {
            return Err(invalid());
        }
        let mut hash = Sha256::new();
        let mut input = fs::File::open(path)?.take(MAX + 1);
        let mut buffer = [0; 65536];
        let mut n = 0;
        loop {
            let count = input.read(&mut buffer)?;
            if count == 0 {
                break;
            }
            n += count as u64;
            hash.update(&buffer[..count]);
        }
        if !(1..=MAX).contains(&n) || hex(hash) != self.hash {
            return Err(invalid());
        }
        Ok(())
    }
    /// Transfer ownership only after the helper acknowledges readiness.
    pub fn keep(self) -> PathBuf {
        self.dir.keep().join("setup.exe")
    }
}

fn client() -> io::Result<Client> {
    Client::builder()
        .https_only(true)
        .read_timeout(Duration::from_secs(60))
        .timeout(Duration::from_secs(1200))
        .redirect(redirect::Policy::custom(|a| {
            let u = a.url();
            if a.previous().len() <= 2
                && u.scheme() == "https"
                && u.port().is_none()
                && u.username().is_empty()
                && u.password().is_none()
                && matches!(
                    u.host_str(),
                    Some("release-assets.githubusercontent.com" | "objects.githubusercontent.com")
                )
            {
                a.follow()
            } else {
                a.stop()
            }
        }))
        .build()
        .map_err(io::Error::other)
}
pub async fn download(
    profile: &MigrationProfile,
    m: &Manifest,
    token: &CancellationToken,
    progress: impl Fn(u8),
) -> io::Result<Staged> {
    let url = &m.installer_url;
    if url.host_str() != Some("github.com")
        || url.port().is_some()
        || !url
            .path()
            .starts_with("/adii83/NexaPlay/releases/download/")
        || !url.path().ends_with(".exe")
    {
        return Err(invalid());
    }
    stage(&client()?, profile, m, token, progress).await
}
async fn stage(
    client: &Client,
    profile: &MigrationProfile,
    m: &Manifest,
    token: &CancellationToken,
    progress: impl Fn(u8),
) -> io::Result<Staged> {
    let expected = m.installer_sha256.as_ref().ok_or_else(invalid)?;
    if !m.newer() {
        return Err(invalid());
    }
    let temp = profile.root().join("temp");
    if !fs::symlink_metadata(&temp)?.is_dir() {
        return Err(invalid());
    }
    let dir = tempfile::Builder::new()
        .prefix("update-")
        .tempdir_in(temp)?;
    let part = dir.path().join("setup.download");
    let transfer = async {
        progress(0);
        let mut r = client
            .get(m.installer_url.clone())
            .send()
            .await
            .map_err(io::Error::other)?;
        let total = r.content_length();
        if r.status() != reqwest::StatusCode::OK || total.is_some_and(|n| !(1..=MAX).contains(&n)) {
            return Err(invalid());
        }
        let mut f = tokio::fs::File::create_new(&part).await?;
        let mut hash = Sha256::new();
        let mut count = 0;
        let mut prev = 0;
        while let Some(chunk) = r.chunk().await.map_err(io::Error::other)? {
            count += chunk.len() as u64;
            if count > MAX {
                return Err(invalid());
            }
            hash.update(&chunk);
            f.write_all(&chunk).await?;
            if let Some(n) = total {
                let value = (count * 99 / n) as u8;
                if value > prev {
                    progress(value);
                    prev = value
                }
            }
        }
        if count == 0 || total.is_some_and(|n| n != count) || hex(hash) != *expected {
            return Err(invalid());
        }
        f.flush().await?;
        f.sync_all().await
    };
    tokio::select! {
        biased;
        _=token.cancelled()=>return Err(io::ErrorKind::Interrupted.into()),
        result=transfer=>result?,
    }
    if token.is_cancelled() {
        return Err(io::ErrorKind::Interrupted.into());
    }
    let result = Staged {
        dir,
        hash: expected.clone(),
    };
    fs::rename(part, result.file())?;
    progress(100);
    Ok(result)
}
#[cfg(test)]
mod tests {
    use super::*;
    use std::{cell::Cell, net::TcpListener};
    fn source(payload: &'static str) -> Manifest {
        let server = TcpListener::bind("127.0.0.1:0").unwrap();
        let installer_url = format!("http://{}/", server.local_addr().unwrap())
            .parse()
            .unwrap();
        std::thread::spawn(move || {
            let (mut s, _) = server.accept().unwrap();
            let mut buf = [0; 4096];
            let _ = s.read(&mut buf);
            let _ = write!(s, "HTTP/1.1 {payload}");
        });
        Manifest {
            installer_url,
            version: "2".into(),
            installer_sha256: Some(crate::catalog_update::hex_digest(b"inert")),
            published_at: None,
            mandatory: false,
            release_notes: None,
        }
    }
    #[tokio::test]
    async fn verified_or_removed_cancel_partial_and_tamper() {
        let tmp = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(tmp.path()).unwrap();
        p.initialize().unwrap();
        let client = Client::builder().no_proxy().build().unwrap();
        let token = CancellationToken::new();
        for response in [
            "200 OK\r\nContent-Length: 5\r\n\r\nwrong",
            "200 OK\r\nContent-Length: 8\r\n\r\ninert",
            "206 Partial Content\r\n\r\ninert",
            "200 OK\r\nContent-Length: 536870913\r\n\r\n",
        ] {
            assert!(
                stage(&client, &p, &source(response), &token, |_| {})
                    .await
                    .is_err()
            );
        }
        const OK: &str = "200 OK\r\nContent-Length: 5\r\n\r\ninert";
        let prev = Cell::new(0);
        let staged = stage(&client, &p, &source(OK), &token, |value| {
            assert!(prev.replace(value) <= value);
        })
        .await
        .unwrap();
        assert_eq!(prev.get(), 100);
        staged.verify().unwrap();
        fs::write(staged.file(), "modified").unwrap();
        assert!(staged.verify().is_err());
        drop(staged);
        let failed = stage(&client, &p, &source(OK), &token, |n| {
            if n > 0 {
                token.cancel()
            }
        })
        .await
        .unwrap_err();
        assert_eq!(failed.kind(), io::ErrorKind::Interrupted);
        assert_eq!(fs::read_dir(p.root().join("temp")).unwrap().count(), 0);
    }
}
