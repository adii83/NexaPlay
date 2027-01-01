use crate::catalog::{CatalogError, CatalogStore};
use rusqlite::params;
use serde::Deserialize;
use sha2::{Digest, Sha256};
use std::collections::{HashMap, HashSet};
use url::Url;

#[derive(Debug, Clone, Deserialize, PartialEq, Eq)]
pub struct CatalogManifest {
    pub schema_version: u8,
    pub latest_version: i32,
    pub minimum_supported_version: i32,
    #[serde(default)]
    pub patches: Vec<CatalogPatchEntry>,
}

#[derive(Debug, Clone, Deserialize, PartialEq, Eq)]
pub struct CatalogPatchEntry {
    pub version: i32,
    pub file: String,
    pub size: u64,
    pub sha256: String,
}

#[derive(Debug, Clone, Deserialize, PartialEq, Eq)]
pub struct CatalogPatch {
    pub schema_version: u8,
    pub from_version: i32,
    pub to_version: i32,
    #[serde(default)]
    pub upsert: Vec<CatalogPatchGame>,
    #[serde(default)]
    pub delete: Vec<i32>,
}

#[derive(Debug, Clone, Deserialize, PartialEq, Eq)]
pub struct CatalogPatchGame {
    pub appid: i32,
    pub name: String,
    pub normalized_name: String,
    pub library_capsule: Option<String>,
    pub genre: serde_json::Value,
    pub price_normalized: i32,
    pub price_display: Option<String>,
    pub protection: bool,
    pub tier: String,
    pub pc_requirements: serde_json::Value,
    pub has_denuvo: Option<bool>,
    pub requires_third_party: Option<bool>,
}

impl CatalogManifest {
    pub fn parse(bytes: &[u8]) -> Result<Self, CatalogError> {
        let value: Self = serde_json::from_slice(bytes).map_err(|_| CatalogError::InvalidSchema)?;
        value.validate()?;
        Ok(value)
    }

    pub fn validate(&self) -> Result<(), CatalogError> {
        if self.schema_version != 1
            || self.latest_version <= 0
            || self.minimum_supported_version <= 0
            || self.minimum_supported_version > self.latest_version
        {
            return Err(CatalogError::InvalidSchema);
        }
        let mut versions = HashSet::new();
        for patch in &self.patches {
            if patch.version <= 0
                || patch.size == 0
                || patch.sha256.len() != 64
                || !patch.sha256.chars().all(|c| c.is_ascii_hexdigit())
                || !valid_relative_path(&patch.file)
                || !versions.insert(patch.version)
            {
                return Err(CatalogError::InvalidSchema);
            }
        }
        Ok(())
    }

    pub fn chain(&self, local_version: i32) -> Result<Vec<&CatalogPatchEntry>, CatalogError> {
        self.validate()?;
        if local_version < self.minimum_supported_version {
            return Err(CatalogError::UnsupportedBaseline);
        }
        if local_version >= self.latest_version {
            return Ok(Vec::new());
        }
        if (self.latest_version - local_version) as usize > self.patches.len() {
            return Err(CatalogError::InvalidSchema);
        }
        let by_version: HashMap<_, _> = self.patches.iter().map(|p| (p.version, p)).collect();
        (local_version + 1..=self.latest_version)
            .map(|version| {
                by_version
                    .get(&version)
                    .copied()
                    .ok_or(CatalogError::InvalidSchema)
            })
            .collect()
    }
}

impl CatalogPatchEntry {
    pub fn resolve_url(&self, origin: &Url) -> Result<Url, CatalogError> {
        if !valid_relative_path(&self.file) {
            return Err(CatalogError::InvalidSchema);
        }
        let url = origin
            .join(&self.file)
            .map_err(|_| CatalogError::InvalidSchema)?;
        if url.origin() != origin.origin() || !matches!(url.scheme(), "https" | "http") {
            return Err(CatalogError::InvalidSchema);
        }
        Ok(url)
    }

    pub fn verify(&self, bytes: &[u8]) -> Result<(), CatalogError> {
        if bytes.len() as u64 != self.size {
            return Err(CatalogError::Corrupt);
        }
        let digest = hex_digest(bytes);
        if digest.eq_ignore_ascii_case(&self.sha256) {
            Ok(())
        } else {
            Err(CatalogError::Corrupt)
        }
    }
}

impl CatalogPatch {
    pub fn parse(bytes: &[u8]) -> Result<Self, CatalogError> {
        let value: Self = serde_json::from_slice(bytes).map_err(|_| CatalogError::InvalidSchema)?;
        value.validate()?;
        Ok(value)
    }

    pub fn validate(&self) -> Result<(), CatalogError> {
        if self.schema_version != 1 && self.schema_version != 2
            || self.from_version <= 0
            || Some(self.to_version) != self.from_version.checked_add(1)
        {
            return Err(CatalogError::InvalidSchema);
        }
        let mut ids = HashSet::new();
        for row in &self.upsert {
            if row.appid <= 0
                || row.name.trim().is_empty()
                || row.normalized_name.trim().is_empty()
                || !row.genre.is_array()
                || !row.pc_requirements.is_object()
                || !matches!(row.tier.as_str(), "standard" | "premium")
                || !ids.insert(row.appid)
                || (self.schema_version == 2
                    && (row.has_denuvo.is_none() || row.requires_third_party.is_none()))
            {
                return Err(CatalogError::InvalidSchema);
            }
        }
        if self.delete.iter().any(|id| *id <= 0 || ids.contains(id))
            || self.delete.len() != self.delete.iter().collect::<HashSet<_>>().len()
        {
            return Err(CatalogError::InvalidSchema);
        }
        Ok(())
    }
}

impl CatalogStore {
    /// Apply one validated version step in a single SQLite transaction.
    pub fn apply_patch(&self, patch: &CatalogPatch) -> Result<(), CatalogError> {
        self.apply_checked(patch, &tokio_util::sync::CancellationToken::new())
    }

    pub(crate) fn apply_checked(
        &self,
        patch: &CatalogPatch,
        cancel: &tokio_util::sync::CancellationToken,
    ) -> Result<(), CatalogError> {
        patch.validate()?;
        let mut connection = self.writer()?;
        let tx = connection
            .transaction_with_behavior(rusqlite::TransactionBehavior::Immediate)
            .map_err(|_| CatalogError::Io)?;
        if read_version(&tx)? != patch.from_version {
            return Err(CatalogError::InvalidSchema);
        }
        for row in &patch.upsert {
            if cancel.is_cancelled() {
                return Err(CatalogError::Cancelled);
            }
            tx.execute(
                "INSERT INTO games(appid,name,normalized_name,library_capsule,genre,price_normalized,price_display,protection,tier,pc_requirements,has_denuvo,requires_third_party)
                 VALUES(?,?,?,?,?,?,?,?,?,?,?,?)
                 ON CONFLICT(appid) DO UPDATE SET
                   name=excluded.name,normalized_name=excluded.normalized_name,
                   library_capsule=excluded.library_capsule,genre=excluded.genre,
                   price_normalized=excluded.price_normalized,price_display=excluded.price_display,
                   protection=excluded.protection,tier=excluded.tier,pc_requirements=excluded.pc_requirements,
                   has_denuvo=COALESCE(excluded.has_denuvo,games.has_denuvo),
                   requires_third_party=COALESCE(excluded.requires_third_party,games.requires_third_party)",
                params![row.appid, row.name, row.normalized_name, row.library_capsule,
                    row.genre.to_string(), row.price_normalized, row.price_display.clone().unwrap_or_else(|| "Free".into()),
                    row.protection, row.tier, row.pc_requirements.to_string(), row.has_denuvo, row.requires_third_party],
            ).map_err(|_| CatalogError::InvalidSchema)?;
        }
        for id in &patch.delete {
            if cancel.is_cancelled() {
                return Err(CatalogError::Cancelled);
            }
            tx.execute("DELETE FROM games WHERE appid=?", [id])
                .map_err(|_| CatalogError::InvalidSchema)?;
        }
        if patch.schema_version == 2 {
            tx.execute(
                "INSERT OR IGNORE INTO catalog_meta(key,value) VALUES('steam_sharing_flags','1')",
                [],
            )
            .map_err(|_| CatalogError::InvalidSchema)?;
        }
        tx.execute(
            "UPDATE catalog_meta SET value=? WHERE key='catalog_version'",
            [patch.to_version.to_string()],
        )
        .map_err(|_| CatalogError::InvalidSchema)?;
        tx.execute(
            "UPDATE migration_state SET generation=generation+1 WHERE id=1",
            [],
        )
        .map_err(|_| CatalogError::Io)?;
        if cancel.is_cancelled() {
            return Err(CatalogError::Cancelled);
        }
        tx.commit().map_err(|_| CatalogError::Io)
    }
}

impl CatalogStore {
    pub(crate) fn writer(&self) -> Result<rusqlite::Connection, CatalogError> {
        rusqlite::Connection::open_with_flags(
            self.runtime_path(),
            rusqlite::OpenFlags::SQLITE_OPEN_READ_WRITE,
        )
        .map_err(|_| CatalogError::Io)
    }
    pub fn version(&self) -> Result<i32, CatalogError> {
        read_version(&self.connection)
    }
    pub fn generation(&self) -> Result<u64, CatalogError> {
        self.connection
            .query_row(
                "SELECT generation FROM migration_state WHERE id=1",
                [],
                |row| row.get(0),
            )
            .map_err(|_| CatalogError::Query)
    }
}

fn read_version(db: &rusqlite::Connection) -> Result<i32, CatalogError> {
    db.query_row(
        "SELECT value FROM catalog_meta WHERE key='catalog_version'",
        [],
        |row| row.get::<_, String>(0),
    )
    .map_err(|_| CatalogError::InvalidSchema)?
    .parse()
    .map_err(|_| CatalogError::InvalidSchema)
}

fn valid_relative_path(path: &str) -> bool {
    path.split('/').all(|part| {
        !part.is_empty()
            && !matches!(part, "." | "..")
            && part
                .bytes()
                .all(|b| b.is_ascii_alphanumeric() || b"._-".contains(&b))
    })
}

pub(crate) fn hex_digest(bytes: &[u8]) -> String {
    Sha256::digest(bytes)
        .iter()
        .map(|byte| format!("{byte:02x}"))
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn manifest_chain_and_digest_are_strict() {
        let bytes = b"patch";
        let digest = hex_digest(bytes);
        let entry = CatalogPatchEntry {
            version: 2,
            file: "patches/2.json".into(),
            size: bytes.len() as u64,
            sha256: digest,
        };
        let manifest = CatalogManifest {
            schema_version: 1,
            latest_version: 2,
            minimum_supported_version: 1,
            patches: vec![entry.clone()],
        };
        assert_eq!(manifest.chain(1).unwrap(), vec![&entry]);
        entry.verify(bytes).unwrap();
        let origin = Url::parse("https://catalog.example.test/manifest.json").unwrap();
        assert_eq!(
            entry.resolve_url(&origin).unwrap().path(),
            "/patches/2.json"
        );
        assert!(entry.verify(b"wrong").is_err());
        assert!(entry.verify(b"shorter?").is_err());
        for invalid in [
            "../x",
            "//example.org/a",
            "https://catalog.example.test:99/x",
            "%2e%2e/a",
            r"a\b",
            "/a",
        ] {
            assert!(
                CatalogPatchEntry {
                    file: invalid.into(),
                    ..entry.clone()
                }
                .resolve_url(&origin)
                .is_err()
            );
        }
        assert!(
            CatalogManifest {
                latest_version: 3,
                ..manifest.clone()
            }
            .chain(1)
            .is_err()
        );
        assert!(manifest.chain(i32::MAX).unwrap().is_empty());
    }

    #[test]
    fn patch_rejects_duplicate_and_conflicting_ids() {
        let patch = CatalogPatch {
            schema_version: 1,
            from_version: 1,
            to_version: 2,
            upsert: vec![],
            delete: vec![4, 4],
        };
        assert!(patch.validate().is_err());
    }

    #[test]
    fn patch_applies_upsert_and_delete_as_one_version_step() {
        let dir = tempfile::tempdir().unwrap();
        let seed = dir.path().join("seed.sqlite");
        let runtime = dir.path().join("catalog.sqlite");
        let connection = rusqlite::Connection::open(&seed).unwrap();
        connection
            .execute_batch(
                "CREATE TABLE catalog_meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                 INSERT INTO catalog_meta VALUES ('catalog_version','1');
                 CREATE TABLE games(appid INTEGER PRIMARY KEY,name TEXT NOT NULL,normalized_name TEXT NOT NULL,
                   library_capsule TEXT,genre TEXT NOT NULL,price_normalized INTEGER NOT NULL,
                   price_display TEXT NOT NULL,protection INTEGER NOT NULL,tier TEXT NOT NULL,
                   pc_requirements TEXT NOT NULL);
                 INSERT INTO games VALUES(10,'Old','old','', '[]',100,'Free',0,'standard','{}');",
            )
            .unwrap();
        let store = CatalogStore::open(&runtime, &seed).unwrap();
        let patch = CatalogPatch {
            schema_version: 1,
            from_version: 1,
            to_version: 2,
            upsert: vec![CatalogPatchGame {
                appid: 20,
                name: "New".into(),
                normalized_name: "new".into(),
                library_capsule: None,
                genre: serde_json::json!([]),
                price_normalized: 200,
                price_display: Some("Free".into()),
                protection: false,
                tier: "standard".into(),
                pc_requirements: serde_json::json!({}),
                has_denuvo: None,
                requires_third_party: None,
            }],
            delete: vec![10],
        };
        store.apply_patch(&patch).unwrap();
        let db = rusqlite::Connection::open(runtime).unwrap();
        assert_eq!(
            db.query_row("SELECT COUNT(*) FROM games", [], |r| r.get::<_, i64>(0))
                .unwrap(),
            1
        );
        assert_eq!(
            db.query_row("SELECT appid FROM games", [], |r| r.get::<_, i32>(0))
                .unwrap(),
            20
        );
        assert_eq!(
            db.query_row(
                "SELECT value FROM catalog_meta WHERE key='catalog_version'",
                [],
                |r| r.get::<_, String>(0)
            )
            .unwrap(),
            "2"
        );

        db.execute_batch(
            "CREATE TRIGGER reject_patch BEFORE INSERT ON games BEGIN SELECT RAISE(ABORT, 'interrupt'); END;",
        )
        .unwrap();
        let interrupted = CatalogPatch {
            from_version: 2,
            to_version: 3,
            ..patch
        };
        assert!(store.apply_patch(&interrupted).is_err());
        assert_eq!(
            db.query_row(
                "SELECT value FROM catalog_meta WHERE key='catalog_version'",
                [],
                |r| r.get::<_, String>(0)
            )
            .unwrap(),
            "2"
        );
    }
}
