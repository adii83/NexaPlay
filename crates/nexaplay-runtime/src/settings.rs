//! Read-only system snapshot and explicit, profile-scoped maintenance.
use crate::catalog::{CatalogError, CatalogStore};
use nexaplay_profile::{MigrationProfile, Preferences};
use semver::Version;
use serde_json::{Value, json};
use std::fs;

fn latest(profile: &MigrationProfile) -> Option<Version> {
    let path = profile.config().join("update-status.json");
    let meta = fs::symlink_metadata(&path).ok()?;
    if !meta.is_file() || meta.len() > 16384 {
        return None;
    }
    let data: Value = serde_json::from_slice(&fs::read(path).ok()?).ok()?;
    let version = Version::parse(data["latest"].as_str()?).ok()?;
    (version > Version::parse(env!("CARGO_PKG_VERSION")).ok()?).then_some(version)
}
pub fn snapshot(profile: &MigrationProfile) -> Result<Value, CatalogError> {
    let (pref, _) = profile.preferences().map_err(|_| CatalogError::Io)?;
    let steam = profile.root().join("steam-fixture");
    let libraries = fs::read_dir(steam.join("steamapps"))
        .into_iter()
        .flatten()
        .flatten()
        .filter(|f| {
            f.file_type().is_ok_and(|t| t.is_file())
                && f.file_name()
                    .to_str()
                    .is_some_and(|name| name.starts_with("appmanifest_") && name.ends_with(".acf"))
        })
        .count();
    let status = crate::update::check_fixture(profile, false)
        .ok()
        .or_else(|| crate::update::cached(profile));
    let available = match &status {
        Some(s) => s.manifest.newer().then(|| s.manifest.version.clone()),
        None => latest(profile).map(|v| v.to_string()),
    };
    let manifest = status.as_ref().map(|s| &s.manifest);
    Ok(
        json!({"compact":pref.compact_listing,"version":env!("CARGO_PKG_VERSION"),
        "latest":available,"checked":status.is_some(),
        "notes":manifest.filter(|m|m.newer()).and_then(|m|m.release_notes.as_ref()),
        "mandatory":manifest.is_some_and(|m|m.newer() && m.mandatory),
        "publishedAt":manifest.and_then(|m|m.published_at.as_ref()),"os":std::env::consts::OS,
        "arch":std::env::consts::ARCH,"steam":steam.join("steam.exe").is_file(),"manifests":libraries}),
    )
}
pub fn preferences(profile: &MigrationProfile, compact: bool) -> Result<(), CatalogError> {
    profile
        .save_preferences(Preferences {
            compact_listing: compact,
        })
        .map_err(|_| CatalogError::Io)?;
    Ok(())
}
pub fn catalog_status(db: &CatalogStore) -> Result<i32, CatalogError> {
    db.version()
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn reads_only_newer_valid_update_and_persists_preference() {
        let tmp = tempfile::tempdir().unwrap();
        let p = MigrationProfile::new(tmp.path()).unwrap();
        p.initialize().unwrap();
        let path = p.config().join("update-status.json");
        for latest in ["invalid", "0.0.1", env!("CARGO_PKG_VERSION")] {
            fs::write(&path, json!({"latest":latest}).to_string()).unwrap();
            assert!(snapshot(&p).unwrap()["latest"].is_null());
        }
        fs::write(&path, r#"{"latest":"2.0.1"}"#).unwrap();
        preferences(&p, true).unwrap();
        let data = snapshot(&p).unwrap();
        assert_eq!(data["compact"], true);
        assert_eq!(data["latest"], "2.0.1");
    }
}
