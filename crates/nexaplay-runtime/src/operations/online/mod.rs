//! Online-Fix. The desktop uses only fixtures. A network catalog cannot select a game path.
use super::*;
use std::sync::Arc;
pub(super) mod archive;
mod catalog;
pub(super) mod download;
mod journal;
pub use catalog::Catalog;
#[cfg(test)]
mod tests;

const MAX_FILES: usize = 20_000;
type Progress = dyn Fn(u8) + Send + Sync;
fn payload(root: &Path, name: &str) -> Result<PathBuf> {
    if name.encode_utf16().count() > 2048
        || name.split('/').any(|part| {
            part.eq_ignore_ascii_case(".nexaplay-onlinefix")
                || part.to_ascii_lowercase().starts_with("nexaplay-fix-log-")
        })
    {
        return Err(Error::Invalid);
    }
    path(root, name)
}
#[derive(Clone, Copy, Deserialize, Debug, PartialEq)]
#[serde(rename_all = "camelCase")]
pub enum Request {
    Check,
    Apply,
    Remove,
}
#[derive(Serialize, Debug, PartialEq)]
#[serde(rename_all = "camelCase")]
pub enum Outcome {
    Available,
    Unavailable,
    Present,
    Applied,
    Removed,
    LegacyRemoved,
}

pub async fn execute(
    profile: Arc<MigrationProfile>,
    catalog: &Catalog,
    id: u32,
    request: Request,
    token: CancellationToken,
    progress: Arc<Progress>,
) -> Result<Outcome> {
    if id == 0 || id > i32::MAX as u32 {
        return Err(Error::Invalid);
    }
    let task_profile = profile.clone();
    let cancel = token.clone();
    let (lease, folder, present) = tokio::task::spawn_blocking(move || {
        let lock = Lease::acquire(task_profile.root(), &cancel, Duration::ZERO)?;
        transaction::recover(task_profile.root()).map_err(|_| Error::Recovery)?;
        let folder = platform::installed_folder(&task_profile, id)?;
        let present = folder
            .as_ref()
            .map(|dir| journal::present(dir, id))
            .transpose()?
            .unwrap_or(false);
        Ok::<_, Error>((lock, folder, present))
    })
    .await
    .map_err(|_| Error::Io)??;
    if present && request == Request::Check {
        return Ok(Outcome::Present);
    }
    if request == Request::Remove {
        let game = folder.ok_or(Error::NotInstalled)?;
        return tokio::task::spawn_blocking(move || {
            let _lease = lease;
            progress(10);
            platform::coordinate(
                &mut platform::Fixture(profile.root()),
                false,
                &token,
                Duration::from_secs(30),
                || journal::remove(&game, id, &token),
            )
        })
        .await
        .map_err(|_| Error::Io)?;
    }
    if present {
        return Err(Error::Recovery);
    }
    let Some(entry) = catalog
        .get(&profile, id, &token)
        .await?
        .filter(|row| !row.files.is_empty())
    else {
        return Ok(Outcome::Unavailable);
    };
    if request == Request::Check {
        return Ok(Outcome::Available);
    }
    let game = folder.ok_or(Error::NotInstalled)?;
    let work = tempfile::tempdir_in(path(profile.root(), "temp")?)?;
    let files = download::all(
        &catalog.source,
        profile.root(),
        &entry.files,
        work.path(),
        &token,
        &*progress,
    )
    .await?;
    tokio::task::spawn_blocking(move || {
        let _lease = lease;
        let stage = work.path().join("staging");
        let password = entry
            .password
            .as_deref()
            .filter(|s| !s.is_empty())
            .unwrap_or("online-fix.me");
        let names = archive::extract(&files, &stage, id, password, &token)?;
        progress(75);
        platform::coordinate(
            &mut platform::Fixture(profile.root()),
            false,
            &token,
            Duration::from_secs(30),
            || journal::install(&game, id, &stage, &names, &token, &*progress),
        )?;
        Ok(Outcome::Applied)
    })
    .await
    .map_err(|_| Error::Io)?
}
