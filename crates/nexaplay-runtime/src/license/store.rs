//! Only migration-owned copies. The server must validate every loaded key.
use super::{Plan, Result, Status};
use aes::cipher::{BlockDecryptMut, BlockEncryptMut, KeyIvInit, block_padding::Pkcs7};
use base64::{Engine, engine::general_purpose::STANDARD};
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use std::{
    fs,
    io::{ErrorKind, Read, Write},
    path::{Path, PathBuf},
};
use time::{OffsetDateTime, macros::format_description};

#[derive(Serialize, Deserialize)]
pub(super) struct Record {
    pub license_key: String,
    #[serde(default)]
    pub device_id: Option<String>,
    pub plan: Option<String>,
    pub activated_at: Option<String>,
}

fn regular(path: &Path) -> Result<bool> {
    let m = match fs::symlink_metadata(path) {
        Ok(m) => m,
        Err(e) if e.kind() == ErrorKind::NotFound => return Ok(false),
        _ => return Err(Status::Storage),
    };
    #[cfg(windows)]
    if std::os::windows::fs::MetadataExt::file_attributes(&m) & 0x400 != 0 {
        return Err(Status::Storage);
    }
    if !m.is_file() {
        return Err(Status::Storage);
    }
    Ok(true)
}
pub(super) fn read(path: &Path) -> Result<Option<String>> {
    if !regular(path)? {
        return Ok(None);
    }
    let mut text = String::new();
    fs::File::open(path)
        .map_err(|_| Status::Storage)?
        .take(16385)
        .read_to_string(&mut text)
        .map_err(|_| Status::Invalid)?;
    if text.len() > 16384 {
        return Err(Status::Invalid);
    }
    Ok(Some(text.trim_start_matches('\u{feff}').trim().to_owned()))
}
pub(super) fn remove(path: &Path) -> Result<()> {
    if regular(path)? {
        fs::remove_file(path).map_err(|_| Status::Storage)?;
    }
    Ok(())
}
fn replace(path: &Path, text: &str) -> Result<()> {
    regular(path)?;
    let mut temp = tempfile::NamedTempFile::new_in(path.parent().ok_or(Status::Storage)?)
        .map_err(|_| Status::Storage)?;
    temp.write_all(text.as_bytes())
        .map_err(|_| Status::Storage)?;
    temp.as_file().sync_all().map_err(|_| Status::Storage)?;
    temp.persist(path).map_err(|_| Status::Storage)?;
    Ok(())
}
fn encode(value: &Record, secret: &str, iv: [u8; 16]) -> Result<String> {
    let raw = serde_json::to_vec(value).map_err(|_| Status::Storage)?;
    let cipher =
        cbc::Encryptor::<aes::Aes256>::new_from_slices(&Sha256::digest(secret.as_bytes()), &iv)
            .map_err(|_| Status::Storage)?;
    let encrypted = cipher.encrypt_padded_vec_mut::<Pkcs7>(&raw);
    let mut data = iv.to_vec();
    data.extend(encrypted);
    Ok(STANDARD.encode(data))
}
fn decode(input: &str, secret: &str) -> Result<Record> {
    let bytes = STANDARD
        .decode(input.split_ascii_whitespace().collect::<String>())
        .map_err(|_| Status::Invalid)?;
    if bytes.len() < 32 || !bytes.len().is_multiple_of(16) {
        return Err(Status::Invalid);
    }
    let (iv, data) = bytes.split_at(16);
    let cipher =
        cbc::Decryptor::<aes::Aes256>::new_from_slices(&Sha256::digest(secret.as_bytes()), iv)
            .map_err(|_| Status::Invalid)?;
    let clear = cipher
        .decrypt_padded_vec_mut::<Pkcs7>(data)
        .map_err(|_| Status::Invalid)?;
    let record: Record = serde_json::from_slice(&clear).map_err(|_| Status::Invalid)?;
    if !super::valid_key(&record.license_key) {
        return Err(Status::Invalid);
    }
    Ok(record)
}

#[derive(Clone)]
pub(super) struct Store {
    dir: PathBuf,
    standard: bool,
}
impl Store {
    pub fn new(root: &Path, standard: bool) -> Self {
        Self {
            dir: super::development::store_directory(&root.join("license"), standard),
            standard,
        }
    }
    fn prepare(&self) -> Result<()> {
        let mut dirs = vec![self.dir.as_path()];
        if self.standard {
            dirs.push(self.dir.parent().ok_or(Status::Storage)?);
            dirs.push(
                self.dir
                    .parent()
                    .and_then(Path::parent)
                    .ok_or(Status::Storage)?,
            );
        }
        for path in dirs.into_iter().rev() {
            match fs::create_dir(path) {
                Ok(()) => (),
                Err(e) if e.kind() == ErrorKind::AlreadyExists => (),
                Err(_) => return Err(Status::Storage),
            }
            let meta = fs::symlink_metadata(path).map_err(|_| Status::Storage)?;
            if !meta.is_dir() || meta.file_type().is_symlink() {
                return Err(Status::Storage);
            }
            #[cfg(windows)]
            if std::os::windows::fs::MetadataExt::file_attributes(&meta) & 0x400 != 0 {
                return Err(Status::Storage);
            }
        }
        Ok(())
    }
    fn primary(&self) -> PathBuf {
        self.dir.join("license.dat")
    }
    fn legacy(&self) -> PathBuf {
        self.dir.join("gamehub-copy.dat")
    }
    pub fn load(&self, secret: &str) -> Result<Option<Record>> {
        self.prepare()?;
        let mut value = read(&self.primary())?;
        if value.is_none() && !self.standard {
            value = read(&self.legacy())?;
        }
        value.map(|v| decode(&v, secret)).transpose()
    }
    pub fn save(&self, secret: &str, key: String, device: String, plan: Plan) -> Result<()> {
        self.prepare()?;
        let timestamp = OffsetDateTime::now_utc()
            .format(format_description!(
                "[year]-[month]-[day]T[hour]:[minute]:[second].[subsecond digits:7]Z"
            ))
            .map_err(|_| Status::Storage)?;
        let record = Record {
            license_key: key,
            device_id: Some(device),
            plan: Some(plan.label().to_ascii_lowercase()),
            activated_at: Some(timestamp),
        };
        let mut iv = [0; 16];
        getrandom::fill(&mut iv).map_err(|_| Status::Storage)?;
        replace(&self.primary(), &encode(&record, secret, iv)?)?;
        if !self.standard {
            remove(&self.legacy())?;
        }
        Ok(())
    }
    pub fn delete(&self) -> Result<()> {
        self.prepare()?;
        if !self.standard {
            remove(&self.legacy())?;
        }
        remove(&self.primary())
    }
    pub fn device(&self, collect: impl FnOnce() -> String) -> Result<String> {
        self.prepare()?;
        let path = self.dir.join("device_id.cache");
        if let Some(id) = read(&path)?
            && !id.is_empty()
        {
            if id.len() != 64 || !id.bytes().all(|b| b.is_ascii_hexdigit()) {
                return Err(Status::Invalid);
            }
            return Ok(id);
        }
        let id = collect();
        replace(&path, &id)?;
        Ok(id)
    }
    pub fn reset(&self) -> Result<()> {
        self.delete()?;
        remove(&self.dir.join("device_id.cache"))
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn dotnet_copy_and_byte_format() {
        let sample: serde_json::Value =
            serde_json::from_str(include_str!("../../../../tools/p06/vector.json")).unwrap();
        let secret = "synthetic-only-06";
        let text = sample["encoded"].as_str().unwrap();
        let value = decode(text, secret).unwrap();
        assert_eq!(value.device_id.as_deref(), sample["device"].as_str());
        assert_eq!(
            encode(&value, secret, std::array::from_fn(|i| i as u8)).unwrap(),
            text
        );
        for invalid in ["bad", "AA==", "", &text[..text.len() - 4]] {
            assert!(decode(invalid, secret).is_err())
        }
        assert!(decode(text, "unrelated-fixture").is_err());
        let dir = tempfile::tempdir().unwrap();
        fs::create_dir(dir.path().join("license")).unwrap();
        let main = Store::new(dir.path(), false);
        let dev = Store::new(dir.path(), true);
        fs::write(main.legacy(), text).unwrap();
        assert!(dev.load(secret).unwrap().is_none());
        let record = main.load(secret).unwrap().unwrap();
        dev.save(
            secret,
            record.license_key.clone(),
            "device".into(),
            Plan::Standard,
        )
        .unwrap();
        assert!(main.legacy().exists());
        main.save(secret, record.license_key, "device".into(), Plan::Premium)
            .unwrap();
        assert!(!main.legacy().exists());
        assert_ne!(
            read(&main.primary()).unwrap(),
            read(&dev.primary()).unwrap()
        );
        assert_eq!(
            main.load(secret).unwrap().unwrap().plan.as_deref(),
            Some("premium")
        );
        main.reset().unwrap();
        assert!(dev.load(secret).unwrap().is_some());
    }
}
