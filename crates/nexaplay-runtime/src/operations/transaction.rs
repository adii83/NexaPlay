//! All targets are migration-relative. Stage every replacement before moving
//! originals. A durable journal permits another process to undo interrupted work.
use super::*;
use std::io::Write;
pub(super) type Changes = std::collections::BTreeMap<String, Option<Vec<u8>>>;
const JOURNAL: &str = "plugin-fixture/rollback.json";
#[derive(Serialize, Deserialize)]
struct Plan {
    stage: String,
    targets: Vec<(String, bool)>,
}
fn target(root: &Path, name: &str) -> Result<PathBuf> {
    if ![
        "steam-fixture/config/",
        "plugin-fixture/suspended-lua/config/",
        "plugin-fixture/components/",
        "plugin-fixture/packages/",
        "plugin-fixture/backup/",
    ]
    .iter()
    .any(|p| name.starts_with(p))
        && name != "plugin-fixture/settings.json"
    {
        return Err(Error::Invalid);
    }
    path(root, name)
}
pub(super) fn recover(root: &Path) -> Result<()> {
    let journal = path(root, JOURNAL)?;
    if !journal.try_exists()? {
        return Ok(());
    }
    let plan: Plan =
        serde_json::from_slice(&read(&journal, 8 << 20)?).map_err(|_| Error::Recovery)?;
    if !plan.stage.starts_with(".txn-") || !valid_name(&plan.stage) {
        return Err(Error::Recovery);
    }
    let stage = path(root, &format!("plugin-fixture/{}", plan.stage))?;
    if !stage.is_dir() {
        return Err(Error::Recovery);
    }
    for (i, (name, existed)) in plan.targets.iter().enumerate().rev() {
        let dest = target(root, name)?;
        let backup = path(&stage, &format!("{i}.old"))?;
        if backup.try_exists()? {
            fs::rename(backup, dest)?
        } else if !existed && !stage.join(format!("{i}.new")).try_exists()? && dest.try_exists()? {
            fs::remove_file(dest)?
        }
    }
    fs::remove_file(journal)?;
    let _ = fs::remove_dir_all(stage);
    Ok(())
}
pub(super) fn apply(root: &Path, changes: Changes, token: &CancellationToken) -> Result<()> {
    if changes.is_empty() {
        return Ok(());
    }
    let parent = path(root, "plugin-fixture")?;
    let temp = tempfile::Builder::new()
        .prefix(".txn-")
        .tempdir_in(&parent)?;
    let mut targets = Vec::new();
    let mut total = 0;
    for (i, (name, bytes)) in changes.into_iter().enumerate() {
        check(token)?;
        let dest = target(root, &name)?;
        fs::create_dir_all(dest.parent().ok_or(Error::Invalid)?)?;
        if let Some(bytes) = bytes {
            total += bytes.len();
            if total > 512 << 20 {
                return Err(Error::Invalid);
            }
            let mut file = fs::File::create_new(temp.path().join(format!("{i}.new")))?;
            file.write_all(&bytes)?;
            file.sync_all()?;
        }
        let existed = dest.try_exists()?;
        if existed && !dest.is_file() {
            return Err(Error::Invalid);
        }
        targets.push((name, existed));
    }
    let plan = Plan {
        stage: temp
            .path()
            .file_name()
            .unwrap()
            .to_string_lossy()
            .into_owned(),
        targets,
    };
    let journal = path(root, JOURNAL)?;
    let mut pending = tempfile::NamedTempFile::new_in(parent)?;
    let data = serde_json::to_vec(&plan).map_err(|_| Error::Invalid)?;
    if data.len() > 8 << 20 {
        return Err(Error::Invalid);
    }
    pending.write_all(&data)?;
    pending.as_file().sync_all()?;
    pending
        .persist_noclobber(&journal)
        .map_err(|_| Error::Recovery)?;
    let stage = temp.keep();
    let commit = || -> Result<()> {
        for (i, (name, existed)) in plan.targets.iter().enumerate() {
            check(token)?;
            let dest = target(root, name)?;
            if *existed {
                platform::retry_locked(token, Duration::from_secs(10), || {
                    Ok(fs::rename(&dest, stage.join(format!("{i}.old")))?)
                })?;
            }
            let new = stage.join(format!("{i}.new"));
            if new.try_exists()? {
                fs::rename(new, dest)?
            }
        }
        fs::remove_file(&journal)?;
        Ok(())
    };
    if let Err(e) = commit() {
        recover(root).map_err(|_| Error::Recovery)?;
        return Err(e);
    }
    let _ = fs::remove_dir_all(stage);
    Ok(())
}
