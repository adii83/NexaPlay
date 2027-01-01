//! Verification shared by the offline simulator and the isolated official cache.
pub(super) mod official;
use super::*;
use sha2::{Digest, Sha256};
use std::collections::{BTreeMap, BTreeSet};
use transaction::Changes;

const BOOT: [&str; 4] = [
    "initialize.ps1",
    "Deploy-Local.ps1",
    "dll/cloud_redirect.dll",
    "dll/cloud_redirect.dll.sha256",
];
const MANIFEST: &str = "components-manifest.json";
const PACKAGE: &str = "steam-components.zip";
const CACHE: &str = "plugin-fixture/packages";
const INCOMING: &str = "plugin-fixture/release";
pub(super) fn hash(data: &[u8]) -> String {
    use std::fmt::Write;
    let mut hex = String::with_capacity(64);
    for b in Sha256::digest(data) {
        write!(&mut hex, "{b:02x}").unwrap();
    }
    hex
}
type Map = BTreeMap<String, String>;
#[derive(Deserialize)]
struct Asset {
    asset: String,
    sha256: String,
}
#[derive(Deserialize)]
struct Manifest {
    schema: u32,
    version: semver::Version,
    package: Asset,
    managed_files: Map,
    bootstrap_files: Map,
    #[serde(default)]
    file_groups: Map,
}
impl Manifest {
    fn parse(bytes: &[u8], deployer_pin: &str) -> Result<Self> {
        let m: Self = serde_json::from_slice(bytes).map_err(|_| Error::Invalid)?;
        if m.schema != 1
            || m.package.asset != PACKAGE
            || m.package.sha256.len() != 64
            || !m.package.sha256.bytes().all(|b| b.is_ascii_hexdigit())
            || !m.version.pre.is_empty()
            || !m.version.build.is_empty()
            || !(1..=2048).contains(&m.managed_files.len())
            || m.bootstrap_files.len() != 4
            || BOOT.iter().any(|k| !m.bootstrap_files.contains_key(*k))
            || m.file_groups.iter().any(|(k, v)| {
                !m.managed_files.contains_key(k)
                    || !matches!(v.as_str(), "steam_games" | "shared" | "cloud_fix")
            })
        {
            return Err(Error::Invalid);
        }
        let mut names = BTreeSet::new();
        for (k, v) in m.managed_files.iter().chain(&m.bootstrap_files) {
            let key = k.to_lowercase();
            if !names.insert(key.clone())
                || v.len() != 64
                || !v.bytes().all(|b| b.is_ascii_hexdigit())
                || key
                    .split('/')
                    .any(|p| !valid_name(p) || p.starts_with("unrar"))
                || m.managed_files.contains_key(k)
                    && matches!(
                        key.split('/').next(),
                        Some(
                            "steam.exe"
                                | "config"
                                | "userdata"
                                | "steamapps"
                                | "appcache"
                                | "logs"
                                | "dll"
                                | "cloud_redirect"
                                | "cloud_redirect.dll"
                                | "opensteamtool.toml"
                                | "initialize.ps1"
                                | "deploy-local.ps1"
                                | "components-manifest.json"
                                | "manifest.json"
                        )
                    )
            {
                return Err(Error::Invalid);
            }
        }
        if !m.bootstrap_files[BOOT[1]].eq_ignore_ascii_case(deployer_pin) {
            return Err(Error::Invalid);
        }
        Ok(m)
    }
}
#[derive(Deserialize)]
struct Release {
    tag_name: Option<String>,
    draft: bool,
    prerelease: bool,
    assets: Vec<ReleaseAsset>,
}
#[derive(Deserialize)]
struct ReleaseAsset {
    name: String,
    browser_download_url: String,
    url: Option<String>,
    digest: String,
}
impl Release {
    fn asset(&self, name: &str) -> Result<&ReleaseAsset> {
        let mut matches = self.assets.iter().filter(|a| a.name == name);
        let a = matches.next().ok_or(Error::Invalid)?;
        let (tag, file) = a
            .browser_download_url
            .strip_prefix("https://github.com/adii83/steam-component/releases/download/")
            .and_then(|s| s.split_once('/'))
            .ok_or(Error::Invalid)?;
        if self.draft
            || self.prerelease
            || matches.next().is_some()
            || file != name
            || tag.is_empty()
            || matches!(tag, "." | "..")
            || !tag
                .bytes()
                .all(|c| c.is_ascii_alphanumeric() || b".-_".contains(&c))
            || self.tag_name.as_ref().is_some_and(|s| s != tag)
            || a.url.as_ref().is_some_and(|s| {
                !s.strip_prefix(
                    "https://api.github.com/repos/adii83/steam-component/releases/assets/",
                )
                .is_some_and(|id| {
                    id.parse::<u64>().is_ok_and(|n| n > 0) && id.bytes().all(|b| b.is_ascii_digit())
                })
            })
            || !a
                .digest
                .strip_prefix("sha256:")
                .is_some_and(|s| s.len() == 64 && s.bytes().all(|b| b.is_ascii_hexdigit()))
        {
            return Err(Error::Invalid);
        }
        Ok(a)
    }
    fn verify(&self, name: &str, data: &[u8]) -> Result<()> {
        if self.asset(name)?.digest != format!("sha256:{}", hash(data)) {
            return Err(Error::Invalid);
        }
        Ok(())
    }
}
type Files = BTreeMap<String, Vec<u8>>;
fn package(
    root: &Path,
    source: &str,
    token: &CancellationToken,
) -> Result<(Manifest, Files, Changes)> {
    let load = |name: &str, max| read(&path(root, &format!("{source}/{name}"))?, max);
    let release = load("release.json", 512 << 10)?;
    let r: Release = serde_json::from_slice(&release).map_err(|_| Error::Invalid)?;
    let raw = load(MANIFEST, 1 << 20)?;
    r.verify(MANIFEST, &raw)?;
    let m = Manifest::parse(&raw, &hash(b"fixture-deployer-v1"))?;
    if source == INCOMING
        && path(root, &format!("{CACHE}/candidate.json"))
            .ok()
            .and_then(|file| read(&file, 1 << 20).ok())
            .as_deref()
            != Some(raw.as_slice())
    {
        transaction::apply(
            root,
            Changes::from([(format!("{CACHE}/candidate.json"), Some(raw.clone()))]),
            token,
        )?;
    }
    let bytes = load(PACKAGE, 64 << 20)?;
    r.verify(PACKAGE, &bytes)?;
    let files = verify_files(&m, &bytes, token)?;
    let mut changes = Changes::new();
    if source == INCOMING {
        for (name, data) in [("release.json", release), (MANIFEST, raw), (PACKAGE, bytes)] {
            changes.insert(format!("{CACHE}/{name}"), Some(data));
        }
    }
    Ok((m, files, changes))
}
fn verify_files(m: &Manifest, bytes: &[u8], token: &CancellationToken) -> Result<Files> {
    if !hash(bytes).eq_ignore_ascii_case(&m.package.sha256) {
        return Err(Error::Invalid);
    }
    let mut files = Files::new();
    for (name, data) in payload::unpack_plugin(bytes, token)? {
        let expected = m
            .managed_files
            .get(&name)
            .or_else(|| m.bootstrap_files.get(&name))
            .ok_or(Error::Invalid)?;
        if data.is_empty()
            || !hash(&data).eq_ignore_ascii_case(expected)
            || files.insert(name, data).is_some()
        {
            return Err(Error::Invalid);
        }
    }
    if files.len() != m.managed_files.len() + 4
        || files[BOOT[3]].len() > 256
        || !String::from_utf8_lossy(&files[BOOT[3]])
            .trim()
            .eq_ignore_ascii_case(&m.bootstrap_files[BOOT[2]])
    {
        return Err(Error::Invalid);
    }
    Ok(files)
}
pub(super) fn maintain(
    root: &Path,
    state: &mut State,
    token: &CancellationToken,
    restart: bool,
) -> Result<()> {
    let source = if path(root, &format!("{INCOMING}/release.json"))?.try_exists()? {
        INCOMING
    } else {
        CACHE
    };
    let (mut m, mut files, mut cache) = package(root, source, token)?;
    if state.version.as_ref().is_some_and(|v| v > &m.version) {
        (m, files, cache) = package(root, CACHE, token)?;
        if state.version.as_ref().is_some_and(|v| v > &m.version) {
            return Err(Error::Invalid);
        }
    }
    let mut changes = Changes::new();
    let previous = State::load(root)?;
    state.version = Some(m.version.clone());
    let mut desired = BTreeSet::new();
    for (name, data) in files {
        let active = match m.file_groups.get(&name).map(String::as_str) {
            Some("steam_games") => state.games,
            Some("cloud_fix") => state.cloud,
            _ if name == BOOT[2] => state.cloud,
            _ => m.managed_files.contains_key(&name),
        };
        if !state.master || !active {
            continue;
        }
        desired.insert(name.clone());
        let dest = format!("plugin-fixture/components/{name}");
        let p = path(root, &dest)?;
        if p.try_exists()? {
            let existing = read(&p, 64 << 20)?;
            if existing == data {
                continue;
            }
            let key = hash(&existing);
            if state.components.get(&name) != Some(&key) {
                changes.insert(format!("plugin-fixture/backup/{key}"), Some(existing));
                state.originals.insert(name.clone(), key);
            }
        }
        changes.insert(dest, Some(data));
    }
    for k in state.components.keys().filter(|k| !desired.contains(*k)) {
        let dest = format!("plugin-fixture/components/{k}");
        let p = path(root, &dest)?;
        if p.try_exists()? && hash(&read(&p, 64 << 20)?) != state.components[k] {
            return Err(Error::Recovery);
        }
        let original = if let Some(key) = state.originals.remove(k) {
            let data = read(
                &path(root, &format!("plugin-fixture/backup/{key}"))?,
                64 << 20,
            )?;
            if hash(&data) != key {
                return Err(Error::Recovery);
            }
            Some(data)
        } else {
            None
        };
        changes.insert(dest, original);
    }
    state.components = desired
        .into_iter()
        .map(|k| {
            let h = m
                .managed_files
                .get(&k)
                .unwrap_or(&m.bootstrap_files[BOOT[2]])
                .to_ascii_lowercase();
            (k, h)
        })
        .collect();
    sync_lua(root, state, &mut changes, token)?;
    if !cache.is_empty()
        && cache.iter().all(|(k, v)| {
            path(root, k)
                .ok()
                .and_then(|p| read(&p, 64 << 20).ok())
                .as_ref()
                == v.as_ref()
        })
    {
        cache.clear()
    }
    transaction::apply(root, cache, token)?;
    if changes.is_empty() && !restart {
        if previous == *state {
            return Ok(());
        }
        save(state, &mut changes)?;
        return transaction::apply(root, changes, token);
    }
    save(state, &mut changes)?;
    platform::coordinate(
        &mut platform::Fixture(root),
        restart,
        token,
        Duration::from_secs(30),
        || transaction::apply(root, changes, token),
    )
}

fn sync_lua(
    root: &Path,
    state: &mut State,
    changes: &mut Changes,
    token: &CancellationToken,
) -> Result<()> {
    let active = state.lua_root();
    let other = if active == LIVE { SUSPENDED } else { LIVE };
    // Adopt only legacy pairs with identical contents.
    let dir = path(root, &format!("{other}/config/lua"))?;
    if dir.try_exists()? {
        for f in fs::read_dir(dir)? {
            check(token)?;
            let name = f?.file_name();
            let Some(id) = name
                .to_str()
                .and_then(|s| s.strip_suffix(".lua"))
                .and_then(|s| s.parse::<u32>().ok())
                .filter(|i| *i > 0)
            else {
                continue;
            };
            let [a, b] = lua(other, id);
            let pair = path(root, &a)?;
            if pair.try_exists()? && read(&pair, 64 << 20)? == read(&path(root, &b)?, 64 << 20)? {
                state.members.insert(id);
            }
        }
    }
    let mut size = 0;
    for &id in &state.members {
        for (from, to) in lua(other, id).into_iter().zip(lua(active, id)) {
            check(token)?;
            let src = path(root, &from)?;
            if !src.try_exists()? {
                continue;
            }
            let data = read(&src, 64 << 20)?;
            let dest = path(root, &to)?;
            if dest.try_exists()? {
                let old = read(&dest, 64 << 20)?;
                if old != data {
                    size += old.len();
                    changes.insert(format!("plugin-fixture/backup/{}", hash(&old)), Some(old));
                }
            }
            size += data.len();
            if size > 256 << 20 {
                return Err(Error::Invalid);
            }
            changes.insert(to, Some(data));
            changes.insert(from, None);
        }
    }
    Ok(())
}
