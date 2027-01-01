use serde::Deserialize;
use std::{
    fs,
    io::{self, Read},
    path::Path,
};

const MAX_BYTES: u64 = 16 * 1024;

// Deliberately not Debug or Serialize. These values stay in backend memory.
#[derive(Default, Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
pub struct RuntimeSecrets {
    schema_version: u8,
    pub license: Option<nexaplay_runtime::license::Config>,
    sharing: Option<Sharing>,
    steam_guard: Option<SteamGuard>,
    account_reports: Option<AccountReports>,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct Sharing {
    username: String,
    password: String,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct SteamGuard {
    email: String,
    app_password: String,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct AccountReports {
    bot_token: String,
    chat_id: String,
}

impl RuntimeSecrets {
    #[cfg(not(feature = "boundary-probe"))]
    pub fn website_auth(&self) -> Option<(&str, &str)> {
        if cfg!(feature = "lifecycle-probe") {
            return None;
        }
        self.sharing
            .as_ref()
            .map(|a| (a.username.as_str(), a.password.as_str()))
    }
    #[cfg(not(feature = "boundary-probe"))]
    pub fn report_config(&self) -> Option<(&str, &str)> {
        self.account_reports
            .as_ref()
            .map(|a| (a.bot_token.as_str(), a.chat_id.as_str()))
    }
    pub fn load(config_dir: &Path) -> io::Result<Self> {
        let path = config_dir.join("secrets.json");
        let metadata = match fs::symlink_metadata(&path) {
            Ok(metadata) => metadata,
            Err(error) if error.kind() == io::ErrorKind::NotFound => {
                return Ok(Self {
                    schema_version: 1,
                    ..Self::default()
                });
            }
            Err(_) => return Err(invalid()),
        };
        #[cfg(windows)]
        let redirected = {
            use std::os::windows::fs::MetadataExt;
            metadata.file_attributes() & 0x400 != 0
        };
        #[cfg(not(windows))]
        let redirected = metadata.file_type().is_symlink();
        if redirected || !metadata.is_file() || metadata.len() > MAX_BYTES {
            return Err(invalid());
        }
        let mut bytes = Vec::new();
        fs::File::open(path)
            .map_err(|_| invalid())?
            .take(MAX_BYTES + 1)
            .read_to_end(&mut bytes)
            .map_err(|_| invalid())?;
        if bytes.len() as u64 > MAX_BYTES {
            return Err(invalid());
        }
        let config: Self = serde_json::from_slice(&bytes).map_err(|_| invalid())?;
        if config.schema_version != 1 {
            return Err(invalid());
        }
        let mut values = Vec::new();
        if let Some(s) = &config.sharing {
            values.extend([&s.username, &s.password]);
        }
        if let Some(s) = &config.steam_guard {
            values.extend([&s.email, &s.app_password]);
        }
        if let Some(s) = &config.account_reports {
            values.extend([&s.bot_token, &s.chat_id]);
        }
        if values
            .into_iter()
            .any(|s| s.is_empty() || s.len() > 4096 || s.chars().any(char::is_control))
        {
            return Err(invalid());
        }
        Ok(config)
    }
}

fn invalid() -> io::Error {
    io::Error::new(io::ErrorKind::InvalidData, "invalid_private_config")
}

/// Optional, backend-only URLs. Missing configuration keeps the fixture offline.
pub fn catalog_sources(dir: &Path) -> io::Result<Option<nexaplay_runtime::sources::Sources>> {
    let path = dir.join("catalog-sources.json");
    let meta = match fs::symlink_metadata(&path) {
        Ok(m) => m,
        Err(e) if e.kind() == io::ErrorKind::NotFound => return Ok(None),
        Err(e) => return Err(e),
    };
    if !meta.is_file() || meta.len() > MAX_BYTES {
        return Err(invalid());
    }
    #[cfg(windows)]
    if std::os::windows::fs::MetadataExt::file_attributes(&meta) & 0x400 != 0 {
        return Err(invalid());
    }
    let mut bytes = Vec::new();
    fs::File::open(path)?
        .take(MAX_BYTES + 1)
        .read_to_end(&mut bytes)?;
    if bytes.len() as u64 > MAX_BYTES {
        return Err(invalid());
    }
    serde_json::from_slice(&bytes)
        .map(Some)
        .map_err(|_| invalid())
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::time::{SystemTime, UNIX_EPOCH};

    #[test]
    fn optional_file_and_private_runtime_values() {
        let dir = std::env::temp_dir().join(format!(
            "nexaplay-secrets-{}-{}",
            std::process::id(),
            SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap()
                .as_nanos()
        ));
        fs::create_dir_all(&dir).unwrap();
        assert!(RuntimeSecrets::load(&dir).is_ok());
        fs::write(dir.join("secrets.json"), br#"{"schemaVersion":1,"sharing":{"username":"synthetic","password":"fixture-only"},"steamGuard":{"email":"fixture@example.invalid","appPassword":"fixture-only"},"accountReports":{"botToken":"fixture-only","chatId":"fixture-only"}}"#).unwrap();
        let config = RuntimeSecrets::load(&dir).unwrap();
        assert_eq!(config.sharing.unwrap().password, "fixture-only");
        fs::remove_dir_all(dir).unwrap();
    }

    #[test]
    fn rejects_corruption_unknown_fields_versions_and_oversize_without_echo() {
        let dir = std::env::temp_dir().join(format!(
            "nexaplay-secrets-invalid-{}-{}",
            std::process::id(),
            SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap()
                .as_nanos()
        ));
        fs::create_dir_all(&dir).unwrap();
        for bytes in [
            b"not-json-secret".to_vec(),
            br#"{"schemaVersion":2}"#.to_vec(),
            br#"{"schemaVersion":1,"extra":"secret"}"#.to_vec(),
            br#"{"schemaVersion":1,"sharing":{"username":"x","password":""}}"#.to_vec(),
            vec![b'x'; MAX_BYTES as usize + 1],
        ] {
            fs::write(dir.join("secrets.json"), bytes).unwrap();
            let error = RuntimeSecrets::load(&dir).err().unwrap();
            assert_eq!(error.to_string(), "invalid_private_config");
        }
        fs::remove_dir_all(dir).unwrap();
    }
}
