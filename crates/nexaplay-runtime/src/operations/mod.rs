//! Operations for the migration profile only. No host Steam paths or privileged writes.
pub mod bypass;
pub mod helper;
mod mode;
pub mod online;
mod payload;
pub mod platform;
mod plugin;
pub use plugin::official::{VerifiedRelease, refresh_official};
mod transaction;
use nexaplay_profile::MigrationProfile;
use serde::{Deserialize, Serialize};
use std::{
    fs, io,
    path::{Path, PathBuf},
    time::{Duration, Instant},
};
use tokio_util::sync::CancellationToken;

type Result<T> = std::result::Result<T, Error>;
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Error {
    Busy,
    Invalid,
    Cancelled,
    Declined,
    Access,
    Locked,
    Timeout,
    Pending,
    Installed,
    Source,
    Io,
    Recovery,
    NotInstalled,
    RateLimited,
    Modified,
}
impl From<io::Error> for Error {
    fn from(e: io::Error) -> Self {
        match e.raw_os_error() {
            Some(32 | 33 | 1224) => Self::Locked,
            Some(5 | 740 | 1314) => Self::Access,
            Some(1223) => Self::Declined,
            _ => Self::Io,
        }
    }
}
fn check(cancel: &CancellationToken) -> Result<()> {
    if cancel.is_cancelled() {
        Err(Error::Cancelled)
    } else {
        Ok(())
    }
}
fn valid_name(s: &str) -> bool {
    let stem = s
        .split('.')
        .next()
        .unwrap_or("")
        .trim_end()
        .to_ascii_uppercase();
    !s.is_empty()
        && !s.ends_with(['.', ' '])
        && !s
            .chars()
            .any(|c| c.is_control() || r#"<>:"/\|?*"#.contains(c))
        && !matches!(
            stem.as_str(),
            "CON" | "NUL" | "PRN" | "AUX" | "CONIN$" | "CONOUT$"
        )
        && !((stem.starts_with("COM") || stem.starts_with("LPT"))
            && stem.chars().count() == 4
            && stem.ends_with(['1', '2', '3', '4', '5', '6', '7', '8', '9', '¹', '²', '³']))
}
fn safe(meta: &fs::Metadata) -> bool {
    #[cfg(windows)]
    if std::os::windows::fs::MetadataExt::file_attributes(meta) & 0x400 != 0 {
        return false;
    }
    !meta.is_symlink()
}
fn path(root: &Path, relative: &str) -> Result<PathBuf> {
    let mut p = root.to_owned();
    if !safe(&fs::symlink_metadata(root)?) {
        return Err(Error::Invalid);
    }
    for part in relative.split('/') {
        if !valid_name(part) {
            return Err(Error::Invalid);
        }
        p.push(part);
        match fs::symlink_metadata(&p) {
            Ok(meta) if !safe(&meta) => return Err(Error::Invalid),
            Err(e) if e.kind() != io::ErrorKind::NotFound => return Err(e.into()),
            _ => (),
        }
    }
    Ok(p)
}
fn read(p: &Path, max: u64) -> Result<Vec<u8>> {
    use io::Read;
    let mut data = Vec::new();
    fs::File::open(p)?.take(max + 1).read_to_end(&mut data)?;
    if data.len() as u64 > max {
        return Err(Error::Invalid);
    }
    Ok(data)
}
struct Lease {
    _file: fs::File,
}
impl Lease {
    fn acquire(root: &Path, token: &CancellationToken, wait: Duration) -> Result<Self> {
        let start = Instant::now();
        let file = fs::OpenOptions::new()
            .create(true)
            .truncate(false)
            .read(true)
            .write(true)
            .open(path(root, "plugin-fixture/game-operation.lock")?)?;
        loop {
            check(token)?;
            match file.try_lock() {
                Ok(()) => return Ok(Self { _file: file }),
                Err(fs::TryLockError::WouldBlock) if start.elapsed() < wait => {
                    std::thread::sleep(Duration::from_millis(25))
                }
                Err(fs::TryLockError::WouldBlock) => return Err(Error::Busy),
                Err(fs::TryLockError::Error(e)) => return Err(e.into()),
            }
        }
    }
}
#[cfg(test)]
mod tests;

use std::collections::{BTreeMap, BTreeSet};
use transaction::Changes;
const LIVE: &str = "steam-fixture";
const SUSPENDED: &str = "plugin-fixture/suspended-lua";
const SETTINGS: &str = "plugin-fixture/settings.json";
fn lua(base: &str, id: u32) -> [String; 2] {
    ["stplug-in", "lua"].map(|folder| format!("{base}/config/{folder}/{id}.lua"))
}
#[derive(Clone, Serialize, Deserialize, PartialEq)]
#[serde(deny_unknown_fields)]
struct State {
    master: bool,
    games: bool,
    cloud: bool,
    version: Option<semver::Version>,
    components: BTreeMap<String, String>,
    originals: BTreeMap<String, String>,
    members: BTreeSet<u32>,
    pending: bool,
    #[serde(default)]
    staged: Option<[bool; 3]>,
}
impl State {
    fn load(root: &Path) -> Result<Self> {
        let file = path(root, SETTINGS)?;
        if !file.try_exists()? {
            return Ok(Self {
                master: true,
                games: true,
                cloud: true,
                version: None,
                components: BTreeMap::new(),
                originals: BTreeMap::new(),
                members: BTreeSet::new(),
                pending: false,
                staged: None,
            });
        }
        serde_json::from_slice(&read(&file, 4 << 20)?).map_err(|_| Error::Invalid)
    }
    fn lua_root(&self) -> &'static str {
        if self.master && self.games {
            LIVE
        } else {
            SUSPENDED
        }
    }
}
fn save(state: &State, changes: &mut Changes) -> Result<()> {
    let bytes = serde_json::to_vec(state).map_err(|_| Error::Invalid)?;
    if bytes.len() > 4 << 20 {
        return Err(Error::Invalid);
    }
    changes.insert(SETTINGS.to_owned(), Some(bytes));
    Ok(())
}
#[derive(Deserialize, Debug)]
#[serde(tag = "kind", deny_unknown_fields, rename_all = "camelCase")]
pub enum Action {
    Startup {},
    Health {},
    Add { id: u32 },
    Remove { id: u32 },
    Restart {},
    Master { enabled: bool },
    Games { enabled: bool },
    Cloud { enabled: bool },
}
#[derive(Serialize, Debug)]
pub struct Status {
    pub master: bool,
    pub games: bool,
    pub cloud: bool,
    pub pending: bool,
    pub version: Option<semver::Version>,
    pub available: bool,
}
pub fn run(
    profile: &MigrationProfile,
    action: Action,
    token: &CancellationToken,
) -> Result<Status> {
    let root = profile.root();
    let _lock = Lease::acquire(root, token, Duration::ZERO)?;
    transaction::recover(root).map_err(|_| Error::Recovery)?;
    let mut state = State::load(root)?;
    let available = path(root, "plugin-fixture/release/release.json")?.try_exists()?
        || path(root, "plugin-fixture/packages/release.json")?.try_exists()?;
    let mut changes = Changes::new();
    match action {
        Action::Add { id } | Action::Remove { id } => {
            if id == 0 || id > i32::MAX as u32 {
                return Err(Error::Invalid);
            }
            if matches!(action, Action::Add { .. }) {
                let payload = payload::fetch(root, id, token)?;
                for dest in lua(state.lua_root(), id) {
                    changes.insert(dest, Some(payload.lua.clone()));
                }
                for (name, data) in payload.manifests {
                    changes.insert(format!("{LIVE}/config/depotcache/{name}"), Some(data));
                }
                state.members.insert(id);
            } else {
                if platform::manifest(profile, id)?.is_some() {
                    return Err(Error::Installed);
                }
                for file in lua(LIVE, id).into_iter().chain(lua(SUSPENDED, id)) {
                    for dest in [format!("{file}.disabled"), file] {
                        if path(root, &dest)?.try_exists()? {
                            changes.insert(dest, None);
                        }
                    }
                }
                state.members.remove(&id);
            }
            state.pending = true;
            save(&state, &mut changes)?;
        }
        Action::Restart {} => {
            if let Some([master, games, cloud]) = state.staged {
                state.master = master;
                state.games = games;
                state.cloud = cloud;
                plugin::maintain(root, &mut state, token, true)?;
            } else {
                platform::coordinate(
                    &mut platform::Fixture(root),
                    true,
                    token,
                    Duration::from_secs(30),
                    || Ok(()),
                )?;
            }
            state.staged = None;
            state.pending = false;
            save(&state, &mut changes)?;
        }
        Action::Startup {} if !available || state.staged.is_some() => (),
        _ => {
            let mut previous = state.clone();
            match action {
                Action::Master { enabled } => state.master = enabled,
                Action::Games { enabled } => state.games = enabled,
                Action::Cloud { enabled } => state.cloud = enabled,
                _ => (),
            }
            if !available {
                return Err(Error::Source);
            }
            state.staged = None;
            if let Err(e) = plugin::maintain(root, &mut state, token, false) {
                if e != Error::Locked {
                    return Err(e);
                }
                previous.staged = Some([state.master, state.games, state.cloud]);
                save(&previous, &mut changes)?;
                transaction::apply(root, changes, token)?;
                return Err(Error::Pending);
            }
        }
    }
    transaction::apply(root, changes, token)?;
    Ok(Status {
        master: state.master,
        games: state.games,
        cloud: state.cloud,
        pending: state.pending || state.staged.is_some(),
        version: state.version,
        available,
    })
}
