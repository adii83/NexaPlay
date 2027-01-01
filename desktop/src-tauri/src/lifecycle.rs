//! Bounded, backend-only diagnostics. Events cannot carry payloads or secrets.
use serde::Serialize;
use std::{
    fs::{self, OpenOptions},
    io::{self, Write},
    path::{Path, PathBuf},
    sync::{
        Mutex,
        atomic::{AtomicBool, Ordering},
    },
    time::{Instant, SystemTime, UNIX_EPOCH},
};

const MAX_LOG_BYTES: u64 = 256 * 1024;

#[derive(Clone, Copy, Serialize)]
#[serde(rename_all = "snake_case")]
pub enum Failure {
    Runtime,
    Profile,
    Log,
    Config,
    Webview,
    Window,
}

#[derive(Serialize)]
#[serde(tag = "event", rename_all = "snake_case")]
pub enum Event {
    #[cfg(windows)]
    WebviewBudget {
        confirmed: u32,
        failed: u32,
    },
    #[cfg(windows)]
    MemoryTarget {
        low: bool,
        confirmed: bool,
    },
    StartupStarted,
    ProfileReady,
    ConfigReady,
    WindowCreated {
        width: u32,
        height: u32,
        scale: f64,
    },
    PageLoaded,
    UiReady,
    Resized {
        width: u32,
        height: u32,
    },
    ScaleChanged {
        scale: f64,
    },
    CloseRequested,
    WindowDestroyed,
    ExitRequested {
        code: Option<i32>,
    },
    Exit,
    ProcessExit {
        code: i32,
    },
    StartupFailed {
        code: Failure,
    },
    #[cfg(feature = "lifecycle-probe")]
    ProbeZoom {
        zoom: f64,
    },
}

#[derive(Serialize)]
struct Record<'a> {
    schema_version: u8,
    pid: u32,
    unix_ms: u128,
    elapsed_ms: u128,
    #[serde(flatten)]
    event: &'a Event,
}

pub struct Lifecycle {
    started: Instant,
    log: Mutex<Option<PathBuf>>,
    ui_ready: AtomicBool,
    exiting: AtomicBool,
    last_resize: Mutex<Option<Instant>>,
}

impl Lifecycle {
    pub fn new() -> Self {
        Self {
            started: Instant::now(),
            log: Mutex::new(None),
            ui_ready: AtomicBool::new(false),
            exiting: AtomicBool::new(false),
            last_resize: Mutex::new(None),
        }
    }

    pub fn attach(&self, directory: &Path) -> io::Result<()> {
        let path = directory.join("lifecycle.jsonl");
        validate_file(&path)?;
        validate_file(&path.with_extension("previous.jsonl"))?;
        self.write_event(&path, &Event::StartupStarted)?;
        *self.log.lock().map_err(|_| io::Error::other("log_lock"))? = Some(path);
        Ok(())
    }

    pub fn record(&self, event: Event) {
        let Ok(log) = self.log.lock() else { return };
        let Some(path) = log.as_ref() else { return };
        // Later diagnostics are best effort; failure of the first startup write
        // is propagated by attach, before the shell can claim readiness.
        let _ = self.write_event(path, &event);
    }

    fn write_event(&self, path: &Path, event: &Event) -> io::Result<()> {
        let record = Record {
            schema_version: 1,
            pid: std::process::id(),
            unix_ms: SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap_or_default()
                .as_millis(),
            elapsed_ms: self.started.elapsed().as_millis(),
            event,
        };
        // One small write per lifecycle event; resize bursts are sampled below.
        // Never print raw I/O/serde errors, paths, URLs or caller data.
        append_record(path, &record, MAX_LOG_BYTES)
    }

    pub fn ready(&self) {
        if !self.ui_ready.swap(true, Ordering::Relaxed) {
            self.record(Event::UiReady);
        }
    }

    pub fn begin_exit(&self) -> bool {
        !self.exiting.swap(true, Ordering::Relaxed)
    }

    pub fn resized(&self, width: u32, height: u32) {
        let Ok(mut last) = self.last_resize.lock() else {
            return;
        };
        if last.is_none_or(|time| time.elapsed().as_millis() >= 100) {
            self.record(Event::Resized { width, height });
            *last = Some(Instant::now());
        }
    }
}

fn validate_file(path: &Path) -> io::Result<()> {
    match fs::symlink_metadata(path) {
        Ok(metadata) => {
            #[cfg(windows)]
            let redirected = {
                use std::os::windows::fs::MetadataExt;
                metadata.file_attributes() & 0x400 != 0
            };
            #[cfg(not(windows))]
            let redirected = metadata.file_type().is_symlink();
            if redirected || !metadata.is_file() {
                return Err(io::Error::other("invalid_log_file"));
            }
            Ok(())
        }
        Err(error) if error.kind() == io::ErrorKind::NotFound => Ok(()),
        Err(error) => Err(error),
    }
}

fn append_record(path: &Path, record: &Record<'_>, limit: u64) -> io::Result<()> {
    let mut line = serde_json::to_vec(record)?;
    line.push(b'\n');
    validate_file(path)?;
    let previous = path.with_extension("previous.jsonl");
    validate_file(&previous)?;
    if fs::metadata(&previous).is_ok_and(|metadata| metadata.len() > limit) {
        fs::remove_file(&previous)?;
    }
    let size = fs::metadata(path)
        .map(|metadata| metadata.len())
        .unwrap_or_default();
    if size + line.len() as u64 > limit {
        if previous.exists() {
            fs::remove_file(&previous)?;
        }
        if size > limit {
            fs::remove_file(path)?;
        } else if path.exists() {
            fs::rename(path, &previous)?;
        }
    }
    OpenOptions::new()
        .create(true)
        .append(true)
        .open(path)?
        .write_all(&line)
}

pub fn report_failure(lifecycle: &Lifecycle, failure: Failure) {
    // If the primary profile is unavailable, use a separate migration-only temp
    // profile. Initialization rejects redirected ancestors before creating files.
    if lifecycle.log.lock().is_ok_and(|log| log.is_none())
        && let Ok(profile) = nexaplay_profile::MigrationProfile::new(
            &std::env::temp_dir().join("NexaPlayMigrationDiagnostics"),
        )
        && profile.initialize().is_ok()
    {
        let _ = lifecycle.attach(&profile.logs());
    }
    lifecycle.record(Event::StartupFailed { code: failure });
    let message = match failure {
        Failure::Webview => {
            "WebView2 belum tersedia. Pasang Microsoft Edge WebView2 Runtime lalu coba lagi."
        }
        Failure::Config => "Pengaturan aplikasi bermasalah. Periksa pengaturan lalu buka kembali.",
        Failure::Profile | Failure::Log => {
            "Aplikasi belum dapat dibuka. Periksa izin aplikasi lalu coba lagi."
        }
        Failure::Runtime | Failure::Window => {
            "Aplikasi belum dapat dibuka. Tutup lalu buka kembali."
        }
    };
    rfd::MessageDialog::new()
        .set_title("NexaPlay Migration")
        .set_description(message)
        .set_level(rfd::MessageLevel::Error)
        .set_buttons(rfd::MessageButtons::Ok)
        .show();
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn rotation_reopen_and_failures_stay_bounded_and_redacted() {
        let root = std::env::temp_dir().join(format!(
            "nexaplay-log-test-{}-{}",
            std::process::id(),
            SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap()
                .as_nanos()
        ));
        fs::create_dir(&root).unwrap();
        let path = root.join("lifecycle.jsonl");
        let event = Event::StartupFailed {
            code: Failure::Config,
        };
        let record = Record {
            schema_version: 1,
            pid: 1,
            unix_ms: 1,
            elapsed_ms: 1,
            event: &event,
        };
        for _ in 0..30 {
            append_record(&path, &record, 512).unwrap();
        }
        for file in [&path, &path.with_extension("previous.jsonl")] {
            let text = fs::read_to_string(file).unwrap();
            assert!(text.len() <= 512);
            for line in text.lines() {
                let value: serde_json::Value = serde_json::from_str(line).unwrap();
                assert_eq!(value["code"], "config");
                assert_eq!(value.as_object().unwrap().len(), 6);
            }
        }
        let log = Lifecycle::new();
        log.attach(&root).unwrap();
        log.record(Event::StartupFailed {
            code: Failure::Config,
        });
        log.ready();
        log.ready();
        let text = fs::read_to_string(&path).unwrap();
        assert_eq!(text.matches("ui_ready").count(), 1);
        assert!(!text.contains("nexaplay-log-test-"));
        for line in text.lines() {
            let row: serde_json::Value = serde_json::from_str(line).unwrap();
            assert!(row.as_object().unwrap().keys().all(|key| matches!(
                key.as_str(),
                "schema_version" | "pid" | "unix_ms" | "elapsed_ms" | "event" | "code"
            )));
        }
        fs::remove_file(&path).unwrap();
        fs::create_dir(&path).unwrap();
        assert!(Lifecycle::new().attach(&root).is_err());
        fs::remove_dir_all(root).unwrap();
    }
}
