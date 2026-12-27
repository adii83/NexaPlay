//! Migration-only paths. No production profile or system-operation adapter.
mod store;
use std::{
    fs, io,
    path::{Path, PathBuf},
};
pub use store::{Preferences, Recovery, StoreError};

pub const APP_ID: &str = "org.nexaplay.migration";
const DIRECTORIES: [&str; 9] = [
    "config",
    "data",
    "cache",
    "license",
    "logs",
    "temp",
    "steam-fixture",
    "plugin-fixture",
    "webview",
];

#[derive(Debug)]
pub struct MigrationProfile {
    root: PathBuf,
}

impl MigrationProfile {
    pub fn new(local_app_data: &Path) -> io::Result<Self> {
        if !local_app_data.is_absolute() {
            return Err(io::Error::new(
                io::ErrorKind::InvalidInput,
                "LocalAppData must be absolute",
            ));
        }
        Ok(Self {
            root: local_app_data.join(APP_ID),
        })
    }

    pub fn root(&self) -> &Path {
        &self.root
    }
    pub fn directories(&self) -> impl Iterator<Item = (&'static str, PathBuf)> + '_ {
        DIRECTORIES
            .into_iter()
            .map(|name| (name, self.root.join(name)))
    }
    pub fn webview(&self) -> PathBuf {
        self.root.join("webview")
    }
    pub fn logs(&self) -> PathBuf {
        self.root.join("logs")
    }
    pub fn config(&self) -> PathBuf {
        self.root.join("config")
    }

    /// Validate every path before any write, including ancestors and all fixtures.
    pub fn initialize(&self) -> io::Result<()> {
        for path in
            std::iter::once(self.root.clone()).chain(self.directories().map(|(_, path)| path))
        {
            for ancestor in path.ancestors() {
                match fs::symlink_metadata(ancestor) {
                    Ok(metadata) if is_redirect(&metadata) || !metadata.is_dir() => {
                        return Err(io::Error::new(
                            io::ErrorKind::InvalidInput,
                            "Profile path is redirected or is not a directory",
                        ));
                    }
                    Ok(_) => (),
                    Err(error) if error.kind() == io::ErrorKind::NotFound => (),
                    Err(error) => return Err(error),
                }
            }
        }
        for (_, path) in self.directories() {
            fs::create_dir_all(path)?;
        }
        Ok(())
    }
}

fn is_redirect(metadata: &fs::Metadata) -> bool {
    #[cfg(windows)]
    {
        use std::os::windows::fs::MetadataExt;
        metadata.file_attributes() & 0x400 != 0 // FILE_ATTRIBUTE_REPARSE_POINT, including junctions
    }
    #[cfg(not(windows))]
    {
        metadata.file_type().is_symlink()
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::time::{SystemTime, UNIX_EPOCH};

    fn sandbox() -> PathBuf {
        let nonce = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .unwrap()
            .as_nanos();
        std::env::temp_dir().join(format!("nexaplay-profile-{}-{nonce}", std::process::id()))
    }

    #[test]
    fn every_store_is_separate_and_daily_data_survives_reopen() {
        let base = sandbox();
        for daily in ["NexaPlay", "NexaPlayPlugin", "Steam"] {
            fs::create_dir_all(base.join(daily)).unwrap();
            fs::write(base.join(daily).join("sentinel"), b"daily data").unwrap();
        }
        let profile = MigrationProfile::new(&base).unwrap();
        profile.initialize().unwrap();
        profile.initialize().unwrap();
        let paths: Vec<_> = profile.directories().map(|(_, path)| path).collect();
        assert_eq!(paths.len(), 9);
        for (index, path) in paths.iter().enumerate() {
            assert!(path.is_dir());
            assert_eq!(path.parent(), Some(profile.root()));
            assert!(!paths[..index].contains(path));
            for daily in ["NexaPlay", "NexaPlayPlugin", "Steam"] {
                assert!(!path.starts_with(base.join(daily)));
                assert_eq!(
                    fs::read(base.join(daily).join("sentinel")).unwrap(),
                    b"daily data"
                );
            }
        }
        fs::remove_dir_all(base).unwrap();
    }

    #[test]
    fn refuses_relative_root_and_existing_file_without_partial_writes() {
        assert!(MigrationProfile::new(Path::new("relative")).is_err());
        let base = sandbox();
        let profile = MigrationProfile::new(&base).unwrap();
        fs::create_dir_all(profile.root()).unwrap();
        fs::write(profile.webview(), b"occupied").unwrap();
        assert!(profile.initialize().is_err());
        assert!(!profile.logs().exists());
        assert_eq!(fs::read(profile.webview()).unwrap(), b"occupied");
        fs::remove_dir_all(base).unwrap();
    }

    #[cfg(windows)]
    #[test]
    fn refuses_junction_into_daily_data_before_creating_stores() {
        use std::os::windows::process::CommandExt;
        let base = sandbox();
        let daily = base.join("NexaPlay");
        fs::create_dir_all(&daily).unwrap();
        fs::write(daily.join("sentinel"), b"daily data").unwrap();
        let profile = MigrationProfile::new(&base).unwrap();
        fs::create_dir_all(profile.root()).unwrap();
        let status = std::process::Command::new("cmd.exe")
            .args(["/D", "/C", "mklink", "/J"])
            .arg(profile.webview())
            .arg(&daily)
            .creation_flags(0x08000000)
            .output()
            .unwrap();
        assert!(status.status.success());
        assert!(profile.initialize().is_err());
        assert!(!profile.logs().exists());
        assert_eq!(fs::read(daily.join("sentinel")).unwrap(), b"daily data");
        // Remove the junction itself before cleaning the task-owned sandbox.
        fs::remove_dir(profile.webview()).unwrap();
        fs::remove_dir_all(base).unwrap();
    }
}
