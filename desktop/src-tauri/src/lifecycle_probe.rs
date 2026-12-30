//! Explicit test build only. No probe controls or profile overrides in normal builds.
use nexaplay_profile::MigrationProfile;
use std::{
    fs, io,
    path::Component,
    time::{SystemTime, UNIX_EPOCH},
};

pub fn active() -> bool {
    !cfg!(feature = "boundary-probe") || std::env::var_os("NEXAPLAY_LIFECYCLE_CASE").is_some()
}

pub fn profile() -> io::Result<MigrationProfile> {
    let case = std::env::var("NEXAPLAY_LIFECYCLE_CASE").unwrap_or_else(|_| "normal".into());
    if !matches!(
        case.as_str(),
        "normal"
            | "games"
            | "license"
            | "empty"
            | "invalid-config"
            | "profile-blocked"
            | "log-blocked"
            | "large-data-offline"
    ) {
        return Err(io::Error::other("invalid_probe_case"));
    }
    let base = match std::env::var_os("NEXAPLAY_LIFECYCLE_ROOT") {
        Some(path) => std::path::PathBuf::from(path),
        None => std::env::temp_dir().join(format!(
            "nexaplay-lifecycle-{}-{}",
            std::process::id(),
            SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap_or_default()
                .as_nanos()
        )),
    };
    if !base.is_absolute()
        || !base.starts_with(std::env::temp_dir())
        || base
            .components()
            .any(|part| matches!(part, Component::ParentDir))
        || !base
            .file_name()
            .is_some_and(|name| name.to_string_lossy().starts_with("nexaplay-lifecycle-"))
    {
        return Err(io::Error::other("invalid_probe_root"));
    }
    let profile = MigrationProfile::new(&base)?;
    if case == "profile-blocked" {
        // Validate ancestors before introducing the intentional profile failure.
        profile.initialize()?;
        // A file in a fixed profile directory causes the next initialize to fail.
        fs::remove_dir(profile.root().join("license"))?;
        fs::write(profile.root().join("license"), b"fixture")?;
        return Ok(profile);
    }
    profile.initialize()?;
    match case.as_str() {
        "invalid-config" => fs::write(
            profile.config().join("secrets.json"),
            b"{synthetic-invalid-config",
        )?,
        "log-blocked" => fs::create_dir(profile.logs().join("lifecycle.jsonl"))?,
        "large-data-offline" => {
            let file = fs::File::create(profile.root().join("data").join("catalog.fixture"))?;
            file.set_len(64 * 1024 * 1024)?;
        }
        _ => (),
    }
    Ok(profile)
}

pub fn configure(
    window: &tauri::WebviewWindow,
    log: &crate::lifecycle::Lifecycle,
) -> Result<(), tauri::Error> {
    window.set_title("NexaPlay Lifecycle Probe")?;
    let zoom = std::env::var("NEXAPLAY_LIFECYCLE_ZOOM").unwrap_or_else(|_| "1".into());
    let zoom = match zoom.as_str() {
        "1" => 1.0,
        "1.25" => 1.25,
        "1.5" => 1.5,
        "2" => 2.0,
        _ => 1.0,
    };
    window.set_zoom(zoom)?;
    log.record(crate::lifecycle::Event::ProbeZoom { zoom });
    Ok(())
}

pub fn games_active() -> bool {
    active() && std::env::var("NEXAPLAY_LIFECYCLE_CASE").as_deref() == Ok("games")
}

pub fn empty_active() -> bool {
    active() && std::env::var("NEXAPLAY_LIFECYCLE_CASE").as_deref() == Ok("empty")
}
