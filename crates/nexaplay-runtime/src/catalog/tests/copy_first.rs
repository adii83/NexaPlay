//! Offline rehearsal only. Synthetic client, game and plugin roots share one writer lock.
use super::*;
use crate::{catalog_update::hex_digest, settings, sharing};
use nexaplay_profile::MigrationProfile;
use serde_json::{Value, json};
use std::{collections::BTreeMap, io};
use tempfile::tempdir;

const FILES: [&str; 9] = [
    "NexaPlay/license.dat",
    "NexaPlay/Data/catalog.sqlite",
    "NexaPlay/fix_games.json",
    "NexaPlay/fixture-preferences.json",
    "NexaPlay/account_report_limits.json",
    "NexaPlay/applied_state.json",
    "Game/nexaplay-fix-log-10.log",
    "Game/.nexaplay-onlinefix/20/transaction.json",
    "NexaPlayPlugin/settings.json",
];
fn write(path: &Path, body: impl AsRef<[u8]>) -> io::Result<()> {
    fs::create_dir_all(path.parent().unwrap())?;
    fs::write(path, body)
}
fn digest(root: &Path) -> io::Result<BTreeMap<String, String>> {
    FILES
        .into_iter()
        .map(|name| {
            let path = root.join(name);
            if !path.symlink_metadata()?.is_file() {
                return Err(io::ErrorKind::InvalidData.into());
            }
            Ok((name.into(), hex_digest(&fs::read(path)?)))
        })
        .collect()
}
fn lock(base: &Path) -> io::Result<fs::File> {
    let file = fs::File::options()
        .create(true)
        .truncate(false)
        .write(true)
        .open(base.join("owner.lock"))?;
    file.try_lock().map_err(io::Error::from)?;
    Ok(file)
}
fn copy_image(base: &Path, from: &Path, to: &Path, restore: bool) -> io::Result<()> {
    let _writer = lock(base)?;
    if to.try_exists()?
        || ["-wal", "-shm", "-journal"]
            .iter()
            .any(|s| from.join(format!("{}{s}", FILES[1])).exists())
        || from.join("NexaPlayPlugin/rollback.json").exists()
    {
        return Err(io::ErrorKind::AlreadyExists.into());
    }
    let hashes = digest(from)?;
    let record = json!({"schema":1,"files":hashes});
    if restore && read_json(&from.join("snapshot.json")) != record {
        return Err(io::ErrorKind::InvalidData.into());
    }
    let staging = tempfile::tempdir_in(base)?;
    for name in FILES {
        write(&staging.path().join(name), fs::read(from.join(name))?)?;
    }
    if digest(staging.path())? != hashes || digest(from)? != hashes {
        return Err(io::ErrorKind::InvalidData.into());
    }
    if !restore {
        write(&staging.path().join("snapshot.json"), record.to_string())?;
    }
    fs::rename(staging.path(), to)?;
    Ok(())
}
fn read_json(path: &Path) -> Value {
    serde_json::from_slice(&fs::read(path).unwrap()).unwrap()
}

#[test]
fn isolated_snapshot_import_restore_and_interrupted_writer() {
    let temp = tempdir().unwrap();
    let base = temp.path();
    let old = base.join("old");
    let snapshot = base.join("snapshot");
    let restore = base.join("restored");
    let legacy_key = hex_digest(b"steam:fixture-user").to_ascii_uppercase();
    let new_key = hex_digest(b"fixture-user");
    let put = |index: usize, data: &str| write(&old.join(FILES[index]), data).unwrap();
    put(0, "opaque-fixture");
    fs::create_dir_all(old.join("NexaPlay/Data")).unwrap();
    fixture(&old.join(FILES[1]));
    put(2, r#"[{"appid":10,"title":"Test"}]"#);
    put(3, r#"{"compact":true}"#);
    put(
        4,
        &json!({&legacy_key:{"Date":"1970-01-01","Count":3,"LastSentAt":"1970-01-01T16:55:00Z"}})
            .to_string(),
    );
    put(5, r#"{"10":true,"20":false}"#);
    put(6, "AppID: 10\nFiles:\ninert.txt");
    put(
        7,
        r#"{"Version":1,"AppId":20,"State":"Applied","Files":[]}"#,
    );
    put(
        8,
        r#"{"master":false,"games":false,"cloud":false,"version":null,"components":{},"originals":{}}"#,
    );
    let before = digest(&old).unwrap();
    let backup = || copy_image(base, &old, &snapshot, false);
    let rollback = || copy_image(base, &snapshot, &restore, true);
    let writer = lock(base).unwrap();
    assert!(backup().is_err());
    drop(writer);
    let wal = old.join("NexaPlay/Data/catalog.sqlite-wal");
    write(&wal, b"busy").unwrap();
    assert!(backup().is_err());
    fs::remove_file(wal).unwrap();
    backup().unwrap();
    assert!(backup().is_err());
    assert_eq!(before, digest(&snapshot).unwrap());
    {
        let _writer = lock(base).unwrap();
        let p = MigrationProfile::new(base).unwrap();
        p.initialize().unwrap();
        let target = p.root();
        let file = |index: usize| snapshot.join(FILES[index]);
        fs::copy(file(0), target.join("license/license.dat")).unwrap();
        let catalog = target.join("data/catalog.sqlite");
        let db = CatalogStore::open(&catalog, &file(1)).unwrap();
        assert_eq!(settings::catalog_status(&db).unwrap(), 7);
        let conn = Connection::open(catalog).unwrap();
        conn.execute(
            "INSERT INTO migration_sources(kind,origin,body) VALUES('fix_games','fixture',?1)",
            [fs::read_to_string(file(2)).unwrap()],
        )
        .unwrap();
        assert_eq!(
            db.feed(crate::feeds::FeedKind::FixGames).unwrap().unwrap()[0]["appid"],
            10
        );
        settings::preferences(&p, read_json(&file(3))["compact"].as_bool().unwrap()).unwrap();
        assert!(p.preferences().unwrap().0.compact_listing);
        sharing::reset_notice(target).unwrap();
        let quota = read_json(&file(4));
        let limit = &quota[&legacy_key];
        let at = time::OffsetDateTime::parse(
            limit["LastSentAt"].as_str().unwrap(),
            &time::format_description::well_known::Rfc3339,
        )
        .unwrap()
        .unix_timestamp();
        let history = Connection::open(target.join("data/sharing.sqlite")).unwrap();
        for n in 0..limit["Count"].as_u64().unwrap() {
            history
                .execute(
                    "INSERT INTO reports VALUES (?1,?2,?3,'legacy','')",
                    rusqlite::params![format!("legacy-{n}"), new_key, at],
                )
                .unwrap();
        }
        let report = sharing::Report {
            request_id: uuid::Uuid::from_u128(42).to_string(),
            reason: "other".into(),
            note: String::new(),
        };
        assert_eq!(
            sharing::save_report(target, &new_key, &report, 61199).unwrap()["status"],
            "limited"
        );
        assert_eq!(
            sharing::save_report(target, &new_key, &report, 61200).unwrap()["status"],
            "saved"
        );
        for (id, flag) in read_json(&file(5)).as_object().unwrap() {
            let app = id.parse::<u32>().unwrap();
            if flag == true {
                write(
                    &target.join(format!("steam-fixture/applied/{app}.flag")),
                    b"",
                )
                .unwrap();
            }
        }
        assert!(target.join("steam-fixture/applied/10.flag").exists());
        assert!(!target.join("steam-fixture/applied/20.flag").exists());
        // Opaque plugin and journal schemas stay quarantined. Never replay an incomplete job.
        for name in &FILES[6..] {
            let dest = target.join("data/import-v1").join(name);
            write(&dest, fs::read(snapshot.join(name)).unwrap()).unwrap();
            assert_eq!(hex_digest(&fs::read(dest).unwrap()), before[*name]);
        }
        assert!(!target.join("plugin-fixture/settings.json").exists());
        fs::write(target.join("license/license.dat"), "new").unwrap();
        assert!(rollback().is_err());
    }
    let record = snapshot.join("snapshot.json");
    let saved = fs::read(&record).unwrap();
    fs::write(&record, r#"{"schema":2}"#).unwrap();
    assert!(rollback().is_err());
    fs::write(record, saved).unwrap();
    fs::write(snapshot.join(FILES[0]), "changed").unwrap();
    assert!(rollback().is_err());
    assert!(!restore.exists());
    fs::copy(old.join(FILES[0]), snapshot.join(FILES[0])).unwrap();
    rollback().unwrap();
    assert_eq!(digest(&restore).unwrap(), before);
    assert_eq!(digest(&old).unwrap(), before);
    assert!(rollback().is_err());
}
