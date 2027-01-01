//! Explicit official release verification in an ephemeral profile. No installation.
use nexaplay_profile::MigrationProfile;
use nexaplay_runtime::operations::refresh_official;
use tokio_util::sync::CancellationToken;

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<(), String> {
    let dir = tempfile::tempdir().map_err(|_| "temp")?;
    let profile = MigrationProfile::new(dir.path()).map_err(|_| "profile")?;
    profile.initialize().map_err(|_| "init")?;
    let token = CancellationToken::new();
    for reused in [false, true] {
        let release = refresh_official(&profile, &token)
            .await
            .map_err(|e| format!("release: {e:?}"))?;
        println!("{release:?}");
        if release.reused != reused {
            return Err("unexpected cache state".into());
        }
    }
    Ok(())
}
