use super::*;
use io::{Read, Write};
use sha2::{Digest, Sha256};
use tempfile::NamedTempFile;

const MAX_LOG: u64 = 16 << 20;
#[derive(Serialize, Deserialize, PartialEq)]
enum Phase {
    Applying,
    Applied,
    Removing,
    Removed,
}
#[derive(Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct Journal {
    version: u8,
    app_id: u32,
    state: Phase,
    files: Vec<FileRecord>,
}
#[derive(Serialize, Deserialize)]
#[serde(rename_all = "PascalCase")]
struct FileRecord {
    path: String,
    installed_hash: String,
    original_hash: Option<String>,
}

pub(super) fn save(file: &Path, data: &impl Serialize, limit: u64) -> Result<()> {
    let bytes = serde_json::to_vec(data).map_err(|_| Error::Invalid)?;
    if bytes.len() as u64 > limit {
        return Err(Error::Invalid);
    }
    let mut tmp = NamedTempFile::new_in(file.parent().ok_or(Error::Invalid)?)?;
    tmp.write_all(&bytes)?;
    tmp.as_file().sync_all()?;
    tmp.persist(file).map_err(|e| e.error)?;
    Ok(())
}

fn digest(file: &Path, token: &CancellationToken) -> Result<String> {
    let mut input = fs::File::open(file)?;
    let mut hash = Sha256::new();
    let mut buf = [0; 65536];
    loop {
        check(token)?;
        let n = input.read(&mut buf)?;
        if n == 0 {
            break;
        }
        hash.update(&buf[..n]);
    }
    use std::fmt::Write as _;
    let mut text = String::with_capacity(64);
    for byte in hash.finalize() {
        write!(text, "{byte:02X}").unwrap();
    }
    Ok(text)
}
fn current(file: &Path, token: &CancellationToken) -> Result<Option<String>> {
    if file.try_exists()? {
        digest(file, token).map(Some)
    } else {
        Ok(None)
    }
}

fn replace(
    source: &Path,
    target: &Path,
    expected: &str,
    previous: Option<&str>,
    token: &CancellationToken,
) -> Result<()> {
    let parent = target.parent().ok_or(Error::Invalid)?;
    fs::create_dir_all(parent)?;
    let mut temp = NamedTempFile::new_in(parent)?;
    let mut input = fs::File::open(source)?;
    let mut buf = [0; 65536];
    loop {
        check(token)?;
        let n = input.read(&mut buf)?;
        if n == 0 {
            break;
        }
        temp.write_all(&buf[..n])?;
    }
    temp.as_file().sync_all()?;
    if digest(temp.path(), token)? != expected || current(target, token)?.as_deref() != previous {
        return Err(Error::Modified);
    }
    check(token)?;
    if previous.is_some() {
        temp.persist(target)
    } else {
        temp.persist_noclobber(target)
    }
    .map_err(|e| e.error)?;
    Ok(())
}

fn state(game: &Path, id: u32) -> Result<PathBuf> {
    path(game, &format!(".nexaplay-onlinefix/{id}"))
}
fn legacy(game: &Path, id: u32) -> Result<PathBuf> {
    path(game, &format!("nexaplay-fix-log-{id}.log"))
}
pub(super) fn present(game: &Path, id: u32) -> Result<bool> {
    Ok(state(game, id)?.try_exists()? || legacy(game, id)?.try_exists()?)
}
pub(super) fn install(
    game: &Path,
    id: u32,
    stage: &Path,
    names: &[String],
    token: &CancellationToken,
    progress: &Progress,
) -> Result<()> {
    if names.is_empty() || names.len() > MAX_FILES || present(game, id)? {
        return Err(Error::Recovery);
    }
    let dir = state(game, id)?;
    let parent = dir.parent().ok_or(Error::Invalid)?;
    fs::create_dir_all(parent)?;
    let prepared = tempfile::tempdir_in(parent)?;
    let mut journal = Journal {
        version: 1,
        app_id: id,
        state: Phase::Applying,
        files: Vec::new(),
    };
    for name in names {
        check(token)?;
        let target = payload(game, name)?;
        let installed_hash = digest(&payload(stage, name)?, token)?;
        let original_hash = current(&target, token)?;
        if let Some(hash) = &original_hash {
            let backup = path(prepared.path(), &format!("backup/{name}"))?;
            replace(&target, &backup, hash, None, token)?;
        }
        journal.files.push(FileRecord {
            path: name.clone(),
            installed_hash,
            original_hash,
        });
    }
    save(&prepared.path().join("transaction.json"), &journal, MAX_LOG)?;
    fs::rename(prepared.path(), &dir)?;
    let mut commit = || -> Result<()> {
        for (i, entry) in journal.files.iter().enumerate() {
            let source = payload(stage, &entry.path)?;
            replace(
                &source,
                &payload(game, &entry.path)?,
                &entry.installed_hash,
                entry.original_hash.as_deref(),
                token,
            )?;
            progress((75 + 24 * (i + 1) / names.len()) as u8);
        }
        check(token)?;
        journal.state = Phase::Applied;
        save(&path(&dir, "transaction.json")?, &journal, MAX_LOG)
    };
    if let Err(error) = commit() {
        remove(game, id, &CancellationToken::new()).map_err(|_| Error::Recovery)?;
        return Err(error);
    }
    Ok(())
}
fn valid_hash(hash: &str) -> bool {
    hash.len() == 64 && hash.bytes().all(|b| b.is_ascii_hexdigit())
}
fn verify(
    game: &Path,
    dir: &Path,
    e: &FileRecord,
    token: &CancellationToken,
) -> Result<Option<String>> {
    let target = payload(game, &e.path)?;
    if let Some(hash) = &e.original_hash {
        let backup = path(dir, &format!("backup/{}", e.path))?;
        if digest(&backup, token)? != *hash {
            return Err(Error::Recovery);
        }
    }
    let actual = current(&target, token)?;
    if actual.is_some() && actual != e.original_hash && actual.as_ref() != Some(&e.installed_hash) {
        return Err(Error::Modified);
    }
    Ok(actual)
}
pub(super) fn remove(game: &Path, id: u32, token: &CancellationToken) -> Result<Outcome> {
    let dir = state(game, id)?;
    if !dir.try_exists()? {
        let log = legacy(game, id)?;
        if !log.is_file() {
            return Ok(Outcome::Unavailable);
        }
        let content = String::from_utf8(read(&log, MAX_LOG)?).map_err(|_| Error::Invalid)?;
        let mut targets = BTreeSet::new();
        for line in content
            .trim_start_matches('\u{feff}')
            .lines()
            .map(str::trim)
        {
            if line.is_empty()
                || line == "---"
                || line.starts_with('[')
                || ["date:", "appid:", "files:"]
                    .iter()
                    .any(|s| line.to_ascii_lowercase().starts_with(s))
            {
                continue;
            }
            let target = payload(game, &line.replace('\\', "/"))?;
            if target.is_dir() {
                return Err(Error::Invalid);
            }
            targets.insert(target);
            if targets.len() > MAX_FILES {
                return Err(Error::Invalid);
            }
        }
        for file in targets {
            check(token)?;
            if file.try_exists()? {
                fs::remove_file(file)?
            }
        }
        fs::remove_file(log)?;
        return Ok(Outcome::LegacyRemoved);
    }
    let file = path(&dir, "transaction.json")?;
    if !file.try_exists()? {
        // Legacy clients could stop while preparing backups, before the first commit.
        check(token)?;
        let backup = path(&dir, "backup")?;
        if fs::read_dir(&dir)?.any(|item| !item.is_ok_and(|e| e.path() == backup)) {
            return Err(Error::Recovery);
        }
        if backup.try_exists()? {
            fs::remove_dir_all(backup)?;
        }
        fs::remove_dir(dir)?;
        return Ok(Outcome::Removed);
    }
    let mut journal: Journal =
        serde_json::from_slice(&read(&file, MAX_LOG)?).map_err(|_| Error::Recovery)?;
    if journal.app_id != id
        || journal.version != 1
        || journal.files.is_empty()
        || journal.files.len() > MAX_FILES
    {
        return Err(Error::Recovery);
    }
    let mut names = BTreeSet::new();
    for entry in &mut journal.files {
        check(token)?;
        entry.path = entry.path.replace('\\', "/");
        payload(game, &entry.path)?;
        if !names.insert(entry.path.to_uppercase())
            || !valid_hash(&entry.installed_hash)
            || entry
                .original_hash
                .as_deref()
                .is_some_and(|h| !valid_hash(h))
        {
            return Err(Error::Recovery);
        }
        entry.installed_hash.make_ascii_uppercase();
        if let Some(h) = &mut entry.original_hash {
            h.make_ascii_uppercase()
        }
        if journal.state != Phase::Removed {
            verify(game, &dir, entry, token)?;
        }
    }
    if journal.state != Phase::Removed {
        journal.state = Phase::Removing;
        save(&file, &journal, MAX_LOG)?;
        for entry in journal.files.iter().rev() {
            check(token)?;
            let actual = verify(game, &dir, entry, token)?;
            if actual == entry.original_hash {
                continue;
            }
            let target = payload(game, &entry.path)?;
            if let Some(hash) = &entry.original_hash {
                replace(
                    &path(&dir, &format!("backup/{}", entry.path))?,
                    &target,
                    hash,
                    actual.as_deref(),
                    token,
                )?;
            } else {
                fs::remove_file(target)?;
            }
        }
        journal.state = Phase::Removed;
        save(&file, &journal, MAX_LOG)?;
    }
    let backup = path(&dir, "backup")?;
    if backup.try_exists()? {
        fs::remove_dir_all(backup)?
    }
    if fs::read_dir(&dir)?.any(|item| !item.is_ok_and(|e| e.path() == file)) {
        return Err(Error::Recovery);
    }
    fs::remove_file(file)?;
    fs::remove_dir(dir)?;
    Ok(Outcome::Removed)
}
