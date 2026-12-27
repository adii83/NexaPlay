#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use lifecycle::{Event, Failure, Lifecycle};
use nexaplay_profile::{APP_ID, MigrationProfile};
use serde::Serialize;
use std::{
    num::NonZeroUsize,
    sync::{Arc, RwLock},
};
use tauri::Manager;

mod boundary;
#[cfg(feature = "boundary-probe")]
mod boundary_probe;
mod lifecycle;
#[cfg(feature = "lifecycle-probe")]
mod lifecycle_probe;
mod private_config;

struct RuntimeState {
    _secrets: private_config::RuntimeSecrets,
    lifecycle: Arc<Lifecycle>,
}

#[derive(Serialize)]
struct ShellStatus {
    #[serde(rename = "schemaVersion")]
    schema_version: u8,
    profile: &'static str,
    mode: &'static str,
    version: &'static str,
}

#[tauri::command]
fn shell_status(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    _runtime: tauri::State<'_, RuntimeState>,
) -> Result<ShellStatus, boundary::CommandError> {
    let url = webview
        .url()
        .map_err(|_| boundary::CommandError::new("caller_denied"))?;
    // Native webview identity, not an origin/label supplied in the JSON payload.
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    boundary::validate_status(request.body())?;
    _runtime.lifecycle.ready();
    Ok(ShellStatus {
        schema_version: 1,
        profile: "migration",
        mode: "fixture",
        version: env!("CARGO_PKG_VERSION"),
    })
}

fn select_profile(app: &tauri::App) -> Result<MigrationProfile, Failure> {
    #[cfg(feature = "lifecycle-probe")]
    if lifecycle_probe::active() {
        return lifecycle_probe::profile().map_err(|_| Failure::Profile);
    }
    #[cfg(feature = "boundary-probe")]
    {
        let _ = app;
        boundary_probe::fixture_profile().map_err(|_| Failure::Profile)
    }
    #[cfg(not(feature = "boundary-probe"))]
    {
        MigrationProfile::new(&app.path().local_data_dir().map_err(|_| Failure::Profile)?)
            .map_err(|_| Failure::Profile)
    }
}

fn setup(app: &mut tauri::App, log: &Arc<Lifecycle>) -> Result<(), Failure> {
    if app.config().identifier != APP_ID {
        return Err(Failure::Profile);
    }
    let profile = select_profile(app)?;
    profile.initialize().map_err(|_| Failure::Profile)?;
    log.attach(&profile.logs()).map_err(|_| Failure::Log)?;
    log.record(Event::ProfileReady);
    // Wry shows its own English dialog in Release if window creation is
    // attempted without a runtime. Fail here so we show one recovery action.
    #[cfg(windows)]
    tauri::webview_version().map_err(|_| Failure::Webview)?;
    let secrets =
        private_config::RuntimeSecrets::load(&profile.config()).map_err(|_| Failure::Config)?;
    log.record(Event::ConfigReady);
    app.manage(RuntimeState {
        _secrets: secrets,
        lifecycle: Arc::clone(log),
    });
    profile.write_layout().map_err(|_| Failure::Profile)?;
    // Share Tauri's runtime across views. No catalog I/O until a source is attached.
    app.manage(nexaplay_runtime::Executor::new(
        tauri::async_runtime::handle().inner().clone(),
        NonZeroUsize::new(2).unwrap(),
        8,
    ));
    app.manage(RwLock::new(nexaplay_core::catalog::Snapshot::default()));
    let page_log = Arc::clone(log);
    let window =
        tauri::WebviewWindowBuilder::new(app, "main", tauri::WebviewUrl::App("index.html".into()))
            .title("NexaPlay Migration")
            .inner_size(1100.0, 740.0)
            .min_inner_size(360.0, 480.0)
            .data_directory(profile.webview())
            .on_navigation(|url| boundary::trusted_document(url, cfg!(debug_assertions)))
            .on_new_window(|_, _| tauri::webview::NewWindowResponse::Deny)
            .on_page_load(move |_, payload| {
                if payload.event() == tauri::webview::PageLoadEvent::Finished {
                    page_log.record(Event::PageLoaded);
                }
            })
            .build()
            .map_err(|_| Failure::Window)?;
    let size = window.inner_size().map_err(|_| Failure::Window)?;
    log.record(Event::WindowCreated {
        width: size.width,
        height: size.height,
        scale: window.scale_factor().map_err(|_| Failure::Window)?,
    });
    #[cfg(feature = "lifecycle-probe")]
    if lifecycle_probe::active() {
        lifecycle_probe::configure(&window, log).map_err(|_| Failure::Window)?;
    }
    #[cfg(feature = "boundary-probe")]
    {
        #[cfg(feature = "lifecycle-probe")]
        let boundary_active = !lifecycle_probe::active();
        #[cfg(not(feature = "lifecycle-probe"))]
        let boundary_active = true;
        if boundary_active {
            window
                .set_title("NexaPlay Boundary Probe - Local")
                .map_err(|_| Failure::Window)?;
            app.manage(boundary_probe::Panel::new(&profile));
        }
    }
    Ok(())
}

fn main() {
    let lifecycle = Arc::new(Lifecycle::new());
    let setup_log = Arc::clone(&lifecycle);
    let window_log = Arc::clone(&lifecycle);
    #[cfg(not(feature = "boundary-probe"))]
    let handler: fn(tauri::ipc::Invoke<tauri::Wry>) -> bool =
        tauri::generate_handler![shell_status];
    #[cfg(feature = "boundary-probe")]
    let handler: fn(tauri::ipc::Invoke<tauri::Wry>) -> bool = tauri::generate_handler![
        shell_status,
        boundary_probe::fixture_file_operation,
        boundary_probe::fixture_steam_operation,
        boundary_probe::fixture_sharing
    ];
    let result = tauri::Builder::default()
        .setup(move |app| {
            // Tauri panics on an Err returned by setup at RuntimeReady. Handle
            // expected failures here, then let the event loop perform cleanup.
            if let Err(failure) = setup(app, &setup_log) {
                lifecycle::report_failure(&setup_log, failure);
                setup_log.begin_exit();
                app.handle().exit(1);
            }
            Ok(())
        })
        .on_window_event(move |window, event| {
            if window.label() != "main" {
                return;
            }
            match event {
                tauri::WindowEvent::Resized(size) => window_log.resized(size.width, size.height),
                tauri::WindowEvent::ScaleFactorChanged { scale_factor, .. } => {
                    window_log.record(Event::ScaleChanged {
                        scale: *scale_factor,
                    })
                }
                tauri::WindowEvent::CloseRequested { api, .. } => {
                    window_log.record(Event::CloseRequested);
                    // This shell owns one window and has no background work.
                    // The two-window boundary harness retains Tauri's default.
                    #[cfg(feature = "boundary-probe")]
                    let single_window = window.app_handle().webview_windows().len() == 1;
                    #[cfg(not(feature = "boundary-probe"))]
                    let single_window = true;
                    if single_window && window_log.begin_exit() {
                        api.prevent_close();
                        window.app_handle().exit(0);
                    }
                }
                tauri::WindowEvent::Destroyed => {
                    window_log.record(Event::WindowDestroyed);
                    if window.app_handle().webview_windows().is_empty() && window_log.begin_exit() {
                        window.app_handle().exit(0);
                    }
                }
                _ => (),
            }
        })
        .invoke_handler(handler)
        .build(tauri::generate_context!());
    let event_log = Arc::clone(&lifecycle);
    let code = match result {
        Ok(app) => app.run_return(move |_, event| match event {
            tauri::RunEvent::ExitRequested { code, .. } => {
                event_log.record(Event::ExitRequested { code })
            }
            tauri::RunEvent::Exit => event_log.record(Event::Exit),
            _ => (),
        }),
        Err(_) => {
            lifecycle::report_failure(&lifecycle, Failure::Runtime);
            1
        }
    };
    lifecycle.record(Event::ProcessExit { code });
    std::process::exit(code);
}
