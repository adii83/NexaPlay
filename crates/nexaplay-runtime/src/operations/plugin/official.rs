//! Explicit, read-only GitHub release check. The simulator never loads this cache.
//! The only disk artifacts are inert metadata and the original verified archive.
use super::*;
use reqwest::{Client, Url, header::ACCEPT, redirect};
use tokio::time::timeout;
#[cfg(test)]
mod tests;

const API: &str = "https://api.github.com/repos/adii83/steam-component/releases/latest";
// Reviewed independently in PluginMaintenanceProcess.cs. Never take this from the feed.
const PIN: &str = "b2c9dde14c116ad3749381310107ce49116cb7ae097cb2ee6781ab8842cac15b";
const DIR: &str = "plugin-fixture/packages/official";

#[derive(Debug, PartialEq)]
pub struct VerifiedRelease {
    pub version: semver::Version,
    pub files: usize,
    pub manifest_sha256: String,
    pub package_sha256: String,
    pub reused: bool,
}

fn allowed_redirect(url: &Url) -> bool {
    url.scheme() == "https"
        && url.username().is_empty()
        && url.password().is_none()
        && url.port().is_none()
        && matches!(
            url.host_str(),
            Some("release-assets.githubusercontent.com" | "objects.githubusercontent.com")
        )
}
async fn download(client: &Client, url: &str, max: usize) -> Result<Vec<u8>> {
    let is_api = url == API;
    let mut response = client
        .get(url)
        .header(
            ACCEPT,
            if is_api {
                "application/vnd.github+json"
            } else {
                "application/octet-stream"
            },
        )
        .send()
        .await
        .map_err(|_| Error::Source)?;
    if response.status() != reqwest::StatusCode::OK
        || is_api && response.url().as_str() != API
        || response.content_length().is_some_and(|n| n > max as u64)
    {
        return Err(Error::Source);
    }
    let mut bytes = Vec::new();
    while let Some(chunk) = response.chunk().await.map_err(|_| Error::Source)? {
        if chunk.len() > max - bytes.len() {
            return Err(Error::Invalid);
        }
        bytes.extend_from_slice(&chunk);
    }
    Ok(bytes)
}
impl Release {
    fn official_endpoint(&self, name: &str) -> Result<&str> {
        let a = self.asset(name)?;
        Ok(a.url.as_deref().unwrap_or(&a.browser_download_url))
    }
    fn official_manifest(&self, raw: &[u8]) -> Result<Manifest> {
        self.verify(MANIFEST, raw)?;
        let manifest = Manifest::parse(raw, PIN)?;
        let tag = self.tag_name.as_deref().ok_or(Error::Invalid)?;
        if tag.strip_prefix('v').unwrap_or(tag) != manifest.version.to_string()
            || !self
                .asset(PACKAGE)?
                .digest
                .eq_ignore_ascii_case(&format!("sha256:{}", manifest.package.sha256))
        {
            return Err(Error::Invalid);
        }
        Ok(manifest)
    }
}

fn cached(root: &Path, name: &str, max: u64) -> Result<Option<Vec<u8>>> {
    let file = path(root, &format!("{DIR}/{name}"))?;
    if !file.try_exists()? {
        return Ok(None);
    }
    // An oversized local cache entry is corrupt. Replace it on a valid download.
    match read(&file, max) {
        Err(Error::Invalid) => Ok(None),
        other => other.map(Some),
    }
}
fn candidate(root: &Path, raw: &[u8], token: &CancellationToken) -> Result<()> {
    if cached(root, "candidate.json", 1 << 20)?.as_deref() == Some(raw) {
        return Ok(());
    }
    transaction::apply(
        root,
        Changes::from([(format!("{DIR}/candidate.json"), Some(raw.to_vec()))]),
        token,
    )
}
fn promote(
    root: &Path,
    release: Vec<u8>,
    raw: Vec<u8>,
    bytes: Vec<u8>,
    token: &CancellationToken,
) -> Result<VerifiedRelease> {
    check(token)?;
    let r: Release = serde_json::from_slice(&release).map_err(|_| Error::Invalid)?;
    let m = r.official_manifest(&raw)?;
    r.verify(PACKAGE, &bytes)?;
    let files = verify_files(&m, &bytes, token)?.len();
    let result = VerifiedRelease {
        version: m.version,
        files,
        manifest_sha256: hash(&raw),
        package_sha256: hash(&bytes),
        reused: false,
    };
    let changes = [("release.json", release), (MANIFEST, raw), (PACKAGE, bytes)]
        .into_iter()
        .map(|(name, data)| (format!("{DIR}/{name}"), Some(data)))
        .collect();
    transaction::apply(root, changes, token)?;
    Ok(result)
}
async fn refresh(profile: &MigrationProfile, token: &CancellationToken) -> Result<VerifiedRelease> {
    let root = profile.root();
    let _lease = Lease::acquire(root, token, Duration::ZERO)?;
    transaction::recover(root)?;
    let client = Client::builder()
        .https_only(true)
        .user_agent("NexaPlay-Plugin/1.0")
        .redirect(redirect::Policy::custom(|attempt| {
            if attempt.previous().len() <= 2
                && attempt
                    .previous()
                    .first()
                    .is_some_and(|u| u.as_str() != API)
                && allowed_redirect(attempt.url())
            {
                attempt.follow()
            } else {
                attempt.stop()
            }
        }))
        .build()
        .map_err(|_| Error::Source)?;
    let release = download(&client, API, 512 << 10).await?;
    let r: Release = serde_json::from_slice(&release).map_err(|_| Error::Invalid)?;
    let raw = download(&client, r.official_endpoint(MANIFEST)?, 1 << 20).await?;
    let m = r.official_manifest(&raw)?;
    candidate(root, &raw, token)?;
    if let Some(previous) = cached(root, MANIFEST, 1 << 20)? {
        if let Ok(old) = Manifest::parse(&previous, PIN)
            && old.version > m.version
        {
            return Err(Error::Invalid);
        }
        // Only reuse bytes authenticated against today's response from the fixed API.
        if previous == raw
            && let Some(bytes) = cached(root, PACKAGE, 64 << 20)?
            && r.verify(PACKAGE, &bytes).is_ok()
        {
            let files = verify_files(&m, &bytes, token)?.len();
            return Ok(VerifiedRelease {
                version: m.version,
                files,
                manifest_sha256: hash(&raw),
                package_sha256: hash(&bytes),
                reused: true,
            });
        }
    }
    let bytes = download(&client, r.official_endpoint(PACKAGE)?, 64 << 20).await?;
    promote(root, release, raw, bytes, token)
}

/// Run explicitly on a background runtime with an isolated migration profile.
/// Cancellation drops any outstanding HTTP request. No executable is loaded.
pub async fn refresh_official(
    profile: &MigrationProfile,
    token: &CancellationToken,
) -> Result<VerifiedRelease> {
    tokio::select! {
        biased;
        _=token.cancelled()=>Err(Error::Cancelled),
        result=timeout(Duration::from_secs(90),refresh(profile,token))=>result.map_err(|_|Error::Timeout)?
    }
}
