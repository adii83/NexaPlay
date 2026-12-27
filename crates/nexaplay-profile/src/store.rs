use super::{MigrationProfile, is_redirect};
use serde::{Deserialize, Serialize};
use std::{
    collections::BTreeMap,
    fs::{self, File},
    io::{self, Read, Write},
    path::Path,
};
use tempfile::NamedTempFile;

const MAX_BYTES: u64 = 16 * 1024;
const SCHEMA: u32 = 1;

/// Safe to classify in logs. Never forward parser errors, file names or contents.
#[derive(Debug, PartialEq, Eq)]
pub enum StoreError {
    Io,
    Busy,
    Oversize,
    UnsupportedSchema,
}
impl From<io::Error> for StoreError {
    fn from(_: io::Error) -> Self {
        Self::Io
    }
}

#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Deserialize, Serialize)]
#[serde(deny_unknown_fields)]
pub struct Preferences {
    pub compact_listing: bool,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum Recovery {
    Missing,
    Loaded,
    Recovered,
}

#[derive(Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
struct Document {
    schema_version: u32,
    preferences: Preferences,
}

fn regular_or_missing(path: &Path) -> io::Result<()> {
    match fs::symlink_metadata(path) {
        Ok(m) if is_redirect(&m) || !m.is_file() => Err(io::ErrorKind::InvalidInput.into()),
        Ok(_) => Ok(()),
        Err(e) if e.kind() == io::ErrorKind::NotFound => Ok(()),
        Err(e) => Err(e),
    }
}

fn replace(path: &Path, write: impl FnOnce(&mut File) -> io::Result<()>) -> io::Result<()> {
    regular_or_missing(path)?;
    let mut temp = NamedTempFile::new_in(path.parent().ok_or(io::ErrorKind::InvalidInput)?)?;
    write(temp.as_file_mut())?;
    temp.as_file().sync_all()?;
    temp.persist(path).map_err(|e| e.error)?;
    Ok(())
}

impl MigrationProfile {
    pub fn write_layout(&self) -> io::Result<()> {
        self.initialize()?;
        let layout = self.directories().collect::<BTreeMap<_, _>>();
        replace(&self.config().join("profile-layout.json"), |f| {
            serde_json::to_writer_pretty(f, &layout).map_err(io::Error::other)
        })
    }

    pub fn preferences(&self) -> Result<(Preferences, Recovery), StoreError> {
        self.preferences_transaction(None)
    }
    pub fn save_preferences(&self, value: Preferences) -> Result<Recovery, StoreError> {
        self.preferences_transaction(Some(value))
            .map(|(_, status)| status)
    }

    // Read and validate before every save, including saves from an older binary.
    fn preferences_transaction(
        &self,
        update: Option<Preferences>,
    ) -> Result<(Preferences, Recovery), StoreError> {
        self.initialize()?;
        let dir = self.root().join("data");
        let lock = dir.join("preferences.lock");
        regular_or_missing(&lock)?;
        let guard = File::options()
            .write(true)
            .create(true)
            .truncate(false)
            .open(lock)?;
        guard.try_lock().map_err(|err| match err {
            fs::TryLockError::WouldBlock => StoreError::Busy,
            fs::TryLockError::Error(_) => StoreError::Io,
        })?;
        let path = dir.join("preferences.json");
        regular_or_missing(&path)?;
        let (current, status) = match File::open(&path) {
            Err(e) if e.kind() == io::ErrorKind::NotFound => {
                (Preferences::default(), Recovery::Missing)
            }
            Err(e) => return Err(e.into()),
            Ok(file) => {
                let mut bytes = Vec::new();
                file.take(MAX_BYTES + 1).read_to_end(&mut bytes)?;
                if bytes.len() as u64 > MAX_BYTES {
                    return Err(StoreError::Oversize);
                }
                if let Ok(value) = serde_json::from_slice::<serde_json::Value>(&bytes)
                    && let Some(version) = value.get("schema_version")
                    && version != SCHEMA
                {
                    return Err(StoreError::UnsupportedSchema);
                }
                match serde_json::from_slice::<Document>(&bytes) {
                    Ok(doc) => (doc.preferences, Recovery::Loaded),
                    Err(_) => {
                        replace(&dir.join("preferences.corrupt"), |f| f.write_all(&bytes))?;
                        (Preferences::default(), Recovery::Recovered)
                    }
                }
            }
        };
        let preferences = update.unwrap_or(current);
        if update.is_some() || status == Recovery::Recovered {
            let doc = Document {
                schema_version: SCHEMA,
                preferences,
            };
            replace(&path, |f| {
                serde_json::to_writer(f, &doc).map_err(io::Error::other)
            })?;
        }
        Ok((preferences, status))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn atomic_failure_preserves_last_complete_document() {
        let base = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(base.path()).unwrap();
        p.write_layout().unwrap();
        let path = p.config().join("profile-layout.json");
        let original = fs::read(&path).unwrap();
        assert!(
            replace(&path, |file| {
                file.write_all(b"partial")?;
                Err(io::Error::other("interrupted"))
            })
            .is_err()
        );
        assert_eq!(fs::read(&path).unwrap(), original);
        assert_eq!(fs::read_dir(p.config()).unwrap().count(), 1);
        p.write_layout().unwrap();
        assert_eq!(fs::read(path).unwrap(), original);
    }

    #[test]
    fn reopen_recover_and_preserve_unknown_versions() {
        let base = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(base.path()).unwrap();
        let path = p.root().join("data/preferences.json");
        let prefs = Preferences {
            compact_listing: true,
        };
        assert_eq!(p.preferences().unwrap().1, Recovery::Missing);
        p.save_preferences(prefs).unwrap();
        let p = MigrationProfile::new(base.path()).unwrap();
        assert_eq!(p.preferences().unwrap(), (prefs, Recovery::Loaded));
        fs::write(&path, b"{broken").unwrap();
        assert_eq!(
            p.preferences().unwrap(),
            (Preferences::default(), Recovery::Recovered)
        );
        assert_eq!(
            fs::read(path.with_extension("corrupt")).unwrap(),
            b"{broken"
        );
        assert_eq!(p.preferences().unwrap().1, Recovery::Loaded);
        for (bytes, err) in [
            (
                br#"{"schema_version":2,"private":"sentinel"}"#.to_vec(),
                StoreError::UnsupportedSchema,
            ),
            (vec![0; MAX_BYTES as usize + 1], StoreError::Oversize),
        ] {
            fs::write(&path, &bytes).unwrap();
            let result = p.save_preferences(prefs).unwrap_err();
            assert_eq!(result, err);
            assert!(!format!("{result:?}").contains("sentinel"));
            assert_eq!(fs::read(&path).unwrap(), bytes);
        }
    }

    #[test]
    fn busy_or_failed_backup_never_overwrites_source() {
        let base = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(base.path()).unwrap();
        p.initialize().unwrap();
        let dir = p.root().join("data");
        let guard = File::create(dir.join("preferences.lock")).unwrap();
        guard.try_lock().unwrap();
        assert_eq!(p.preferences(), Err(StoreError::Busy));
        drop(guard);
        fs::write(dir.join("preferences.json"), b"truncated").unwrap();
        fs::create_dir(dir.join("preferences.corrupt")).unwrap();
        assert_eq!(p.preferences(), Err(StoreError::Io));
        assert_eq!(
            fs::read(dir.join("preferences.json")).unwrap(),
            b"truncated"
        );
    }
}
