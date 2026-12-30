//! Stable manifest adapter. Migration builds use only the isolated profile.
use nexaplay_profile::MigrationProfile;
use serde::{Deserialize, Serialize};
use std::{
    fs,
    io::{self, Read, Write},
    path::{Path, PathBuf},
};
use time::{OffsetDateTime, format_description::well_known::Rfc3339};
use url::Url;
pub mod installer;

const CURRENT: &str = env!("CARGO_PKG_VERSION");
const MAX_MANIFEST: u64 = 256 << 10;
const COOLDOWN: i64 = 6 * 3600;
#[derive(Clone, Deserialize, Serialize, Debug)]
#[serde(rename_all = "camelCase")]
pub struct Manifest {
    #[serde(alias = "Version")]
    pub version: String,
    #[serde(alias = "InstallerUrl")]
    installer_url: Url,
    #[serde(default, alias = "InstallerSha256")]
    installer_sha256: Option<String>,
    #[serde(default, alias = "PublishedAt")]
    pub published_at: Option<String>,
    #[serde(default, alias = "Mandatory")]
    pub mandatory: bool,
    #[serde(default, alias = "ReleaseNotes")]
    pub release_notes: Option<Vec<String>>,
}
#[derive(Serialize, Deserialize, Debug)]
pub struct Status {
    pub current: String,
    pub checked: i64,
    pub manifest: Manifest,
}
fn invalid() -> io::Error {
    io::ErrorKind::InvalidData.into()
}
fn parts(s: &str) -> io::Result<[u32; 4]> {
    let s = s
        .trim()
        .strip_prefix(['V', 'v'])
        .unwrap_or(s.trim())
        .split('-')
        .next()
        .unwrap_or_default();
    let mut result = [0; 4];
    if s.is_empty() {
        return Err(invalid());
    }
    for (i, p) in s.split('.').enumerate() {
        if i >= 4 || !p.bytes().all(|c| c.is_ascii_digit()) {
            return Err(invalid());
        }
        result[i] = p.parse::<u32>().map_err(|_| invalid())?;
        if result[i] > i32::MAX as u32 {
            return Err(invalid());
        }
    }
    Ok(result)
}
impl Manifest {
    pub fn parse(bytes: &[u8]) -> io::Result<Self> {
        if bytes.len() as u64 > MAX_MANIFEST {
            return Err(invalid());
        }
        let value: Self = serde_json::from_slice(bytes)?;
        value.validate()
    }
    fn validate(mut self) -> io::Result<Self> {
        self.version = self.version.trim().to_owned();
        parts(&self.version)?;
        let url = &self.installer_url;
        if self.version.len() > 64
            || self.version.chars().any(char::is_control)
            || url.scheme() != "https"
            || !url.username().is_empty()
            || url.password().is_some()
            || url.fragment().is_some()
        {
            return Err(invalid());
        }
        self.installer_sha256 = self
            .installer_sha256
            .map(|s| s.trim().to_ascii_lowercase())
            .filter(|s| !s.is_empty());
        if self
            .installer_sha256
            .as_ref()
            .is_some_and(|s| s.len() != 64 || !s.bytes().all(|b| b.is_ascii_hexdigit()))
        {
            return Err(invalid());
        }
        if let Some(s) = &self.published_at {
            OffsetDateTime::parse(s, &Rfc3339).map_err(|_| invalid())?;
        }
        self.release_notes = Some(
            self.release_notes
                .unwrap_or_default()
                .iter()
                .map(|s| s.trim().to_owned())
                .filter(|s| !s.is_empty())
                .collect(),
        );
        Ok(self)
    }
    pub fn newer(&self) -> bool {
        matches!((parts(&self.version),parts(CURRENT)),(Ok(a),Ok(b)) if a>b)
    }
}
fn read(path: &Path) -> io::Result<Vec<u8>> {
    let m = fs::symlink_metadata(path)?;
    if !m.is_file() || m.len() > MAX_MANIFEST {
        return Err(invalid());
    }
    let mut bytes = vec![];
    fs::File::open(path)?
        .take(MAX_MANIFEST + 1)
        .read_to_end(&mut bytes)?;
    if bytes.len() as u64 > MAX_MANIFEST {
        return Err(invalid());
    }
    Ok(bytes)
}
fn cache(p: &MigrationProfile) -> PathBuf {
    p.config().join("app_update_state.json")
}
pub fn cached(p: &MigrationProfile) -> Option<Status> {
    let mut s: Status = serde_json::from_slice(&read(&cache(p)).ok()?).ok()?;
    if s.current != CURRENT {
        return None;
    }
    s.manifest = s.manifest.validate().ok()?;
    Some(s)
}
fn check(
    p: &MigrationProfile,
    force: bool,
    now: i64,
    fetch: impl FnOnce() -> io::Result<Vec<u8>>,
) -> io::Result<Status> {
    if !force
        && let Some(s) = cached(p)
        && (0..COOLDOWN).contains(&now.saturating_sub(s.checked))
    {
        return Ok(s);
    }
    let status = Status {
        current: CURRENT.into(),
        checked: now,
        manifest: Manifest::parse(&fetch()?)?,
    };
    let mut temp = tempfile::NamedTempFile::new_in(p.config())?;
    let data = serde_json::to_vec(&status)?;
    if data.len() as u64 > MAX_MANIFEST {
        return Err(invalid());
    }
    temp.write_all(&data)?;
    temp.as_file().sync_all()?;
    temp.persist(cache(p)).map_err(|e| e.error)?;
    Ok(status)
}
pub fn save_status(p: &MigrationProfile, status: &Status) -> io::Result<()> {
    let mut temp = tempfile::NamedTempFile::new_in(p.config())?;
    let data = serde_json::to_vec(status)?;
    if data.len() as u64 > MAX_MANIFEST {
        return Err(invalid());
    }
    temp.write_all(&data)?;
    temp.as_file().sync_all()?;
    temp.persist(cache(p)).map_err(|e| e.error)?;
    Ok(())
}
pub fn check_fixture(p: &MigrationProfile, force: bool) -> io::Result<Status> {
    check(p, force, OffsetDateTime::now_utc().unix_timestamp(), || {
        read(&p.config().join("update-stable.json"))
    })
}

/// Explicit metadata-only check. Never select the WinUI installer for the Rust UI.
pub async fn read_stable() -> io::Result<Manifest> {
    const STABLE: &str = "https://raw.githubusercontent.com/adii83/NexaPlay/main/NexaPlay/release/update-stable.json";
    let client = reqwest::Client::builder()
        .https_only(true)
        .redirect(reqwest::redirect::Policy::none())
        .timeout(std::time::Duration::from_secs(30))
        .build()
        .map_err(io::Error::other)?;
    let mut response = client.get(STABLE).send().await.map_err(io::Error::other)?;
    if response.status() != reqwest::StatusCode::OK
        || response.content_length().is_some_and(|n| n > MAX_MANIFEST)
    {
        return Err(invalid());
    }
    let mut bytes = Vec::new();
    while let Some(chunk) = response.chunk().await.map_err(io::Error::other)? {
        if chunk.len() > MAX_MANIFEST as usize - bytes.len() {
            return Err(invalid());
        }
        bytes.extend_from_slice(&chunk);
    }
    Manifest::parse(&bytes)
}
#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    const STABLE: &[u8] = include_bytes!("../../../NexaPlay/release/update-stable.json");
    fn payload(version: &str) -> Vec<u8> {
        serde_json::to_vec(&json!({"version":version,"installerUrl":"https://example.test/setup.exe","installerSha256":"AB".repeat(32),"mandatory":true,"releaseNotes":[" ","  A "],"publishedAt":"2026-12-05T06:37:58+07:00"})).unwrap()
    }
    #[test]
    fn existing_schema_versions_and_rejections() {
        let original = Manifest::parse(STABLE).unwrap();
        assert!(original.installer_sha256.is_some());
        assert!(original.published_at.is_some());
        let m = Manifest::parse(&payload(" v2.3.1.4-beta ")).unwrap();
        assert!(m.mandatory && m.newer());
        assert_eq!(m.release_notes.unwrap(), ["A"]);
        assert_eq!(parts("V2.3.1.4-beta").unwrap(), [2, 3, 1, 4]);
        assert_eq!(parts("1").unwrap(), [1, 0, 0, 0]);
        assert!(!Manifest::parse(&payload(CURRENT)).unwrap().newer());
        for (key, bad) in [
            ("version", "x"),
            ("installerUrl", "http://example.org"),
            ("installerUrl", "https://u@example.org"),
            ("installerSha256", "abc"),
            ("publishedAt", "yesterday"),
        ] {
            let mut v: serde_json::Value = serde_json::from_slice(&payload("1")).unwrap();
            v[key] = json!(bad);
            assert!(Manifest::parse(&serde_json::to_vec(&v).unwrap()).is_err());
        }
    }
    #[test]
    fn six_hour_check_force_offline_and_stale_state() {
        let tmp = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(tmp.path()).unwrap();
        p.initialize().unwrap();
        assert!(cached(&p).is_none());
        check(&p, false, 0, || Ok(payload("2.0"))).unwrap();
        assert_eq!(
            check(&p, false, 21599, || panic!("too early"))
                .unwrap()
                .manifest
                .version,
            "2.0"
        );
        assert!(check(&p, true, 2000, || Err(invalid())).is_err());
        assert_eq!(cached(&p).unwrap().checked, 0);
        check(&p, true, 2100, || Ok(payload("3.0"))).unwrap();
        assert_eq!(
            check(&p, false, 2100 + 21600, || Ok(payload("4.0")))
                .unwrap()
                .manifest
                .version,
            "4.0"
        );
        let mut old = cached(&p).unwrap();
        old.current = "old".into();
        fs::write(cache(&p), serde_json::to_vec(&old).unwrap()).unwrap();
        assert!(cached(&p).is_none());
        fs::write(cache(&p), b"{").unwrap();
        assert!(cached(&p).is_none());
    }
}
