#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

use lifecycle::{Event, Failure, Lifecycle};
use nexaplay_profile::{APP_ID, MigrationProfile};
use nexaplay_runtime::{
    Executor, Failure as JobFailure, Page, Work,
    catalog::CatalogPage,
    sources::{CancellationToken, CatalogRuntime, Sources},
};
use serde::Serialize;
use std::{
    num::NonZeroUsize,
    path::PathBuf,
    sync::{Arc, Mutex, RwLock},
};
use tauri::Manager;

#[cfg(not(feature = "boundary-probe"))]
mod account;
mod boundary;
#[cfg(feature = "boundary-probe")]
mod boundary_probe;
mod lifecycle;
#[cfg(feature = "lifecycle-probe")]
mod lifecycle_probe;
#[cfg(not(feature = "boundary-probe"))]
mod operations;
mod private_config;
#[cfg(not(feature = "boundary-probe"))]
mod sharing;
#[cfg(windows)]
mod webview_budget;
#[cfg(windows)]
mod webview_memory;

#[cfg_attr(
    feature = "boundary-probe",
    expect(
        dead_code,
        reason = "catalog state is omitted from the boundary-only probe"
    )
)]
struct RuntimeState {
    _secrets: private_config::RuntimeSecrets,
    lifecycle: Arc<Lifecycle>,
    catalog: Arc<Mutex<Option<Arc<CatalogRuntime>>>>,
    profile: Arc<MigrationProfile>,
    catalog_page: Mutex<Page>,
    sources: Option<Sources>,
    refreshed: std::sync::atomic::AtomicBool,
    license: nexaplay_runtime::license::License,
    maintenance: tokio::sync::RwLock<()>,
    details: Option<tauri::Url>,
    shutdown: CancellationToken,
    operation: Arc<Mutex<Option<(u32, CancellationToken)>>>,
    online: Arc<nexaplay_runtime::operations::online::Catalog>,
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

#[cfg_attr(
    feature = "boundary-probe",
    expect(
        dead_code,
        reason = "Games command is omitted from the boundary-only probe"
    )
)]
fn job_error(error: JobFailure) -> boundary::CommandError {
    boundary::CommandError::new(match error {
        JobFailure::Cancelled => "cancelled",
        JobFailure::Busy => "busy",
        JobFailure::Worker => "worker_failed",
        JobFailure::Data => "catalog_failed",
    })
}

#[cfg_attr(
    feature = "boundary-probe",
    expect(
        dead_code,
        reason = "Games command is omitted from the boundary-only probe"
    )
)]
#[tauri::command]
async fn games_query(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
    executor: tauri::State<'_, Executor>,
) -> Result<CatalogPage, boundary::CommandError> {
    let url = webview
        .url()
        .map_err(|_| boundary::CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    let query = boundary::validate_games(request.body())?;
    let _guard = runtime.maintenance.read().await;
    let _session = runtime
        .license
        .session()
        .await
        .map_err(|_| boundary::CommandError::new("license_required"))?;
    let catalog = runtime.catalog.clone();
    let profile = runtime.profile.clone();
    let job = {
        let mut page = runtime
            .catalog_page
            .lock()
            .map_err(|_| boundary::CommandError::new("worker_failed"))?;
        executor
            .start(&mut page, move |context| async move {
                let cancellation = context.clone();
                context
                    .blocking(Work::Sqlite, move |worker| {
                        worker.check()?;
                        let mut slot = catalog.lock().map_err(|_| JobFailure::Worker)?;
                        worker.check()?;
                        if slot.is_none() {
                            *slot = Some(
                                CatalogRuntime::open(&profile, &locate_catalog_seed())
                                    .map(Arc::new)
                                    .map_err(|_| JobFailure::Data)?,
                            );
                        }
                        let runtime = slot.as_ref().ok_or(JobFailure::Data)?.clone();
                        drop(slot);
                        worker.check()?;
                        runtime
                            .read(|store| {
                                store.query_cancellable(&query, move || {
                                    cancellation.check().is_err()
                                })
                            })
                            .map_err(|_| JobFailure::Data)
                    })
                    .await
            })
            .map_err(job_error)?
    };
    let message = job.finish().await;
    let outcome = runtime
        .catalog_page
        .lock()
        .map_err(|_| boundary::CommandError::new("worker_failed"))?
        .accept(message)
        .ok_or_else(|| boundary::CommandError::new("stale_result"))?;
    outcome.map_err(job_error)
}

#[cfg(not(feature = "boundary-probe"))]
fn catalog_for(
    webview: &tauri::Webview,
    state: &RuntimeState,
) -> Result<Arc<CatalogRuntime>, boundary::CommandError> {
    let url = webview
        .url()
        .map_err(|_| boundary::CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    state
        .catalog
        .try_lock()
        .ok()
        .and_then(|slot| slot.clone())
        .ok_or_else(|| boundary::CommandError::new("busy"))
}

// The frontend can start this once, after the first page is already visible.
// It cannot choose an origin, force revalidation or read a feed body.
#[cfg(not(feature = "boundary-probe"))]
#[tauri::command]
async fn games_refresh(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<bool, boundary::CommandError> {
    let catalog = catalog_for(&webview, &runtime)?;
    boundary::validate_status(request.body())?;
    let _guard = runtime.maintenance.read().await;
    let _session = runtime
        .license
        .session()
        .await
        .map_err(|_| boundary::CommandError::new("license_required"))?;
    let Some(sources) = runtime.sources.as_ref() else {
        return Ok(false);
    };
    if runtime
        .refreshed
        .swap(true, std::sync::atomic::Ordering::AcqRel)
    {
        return Ok(false);
    }
    catalog
        .refresh_sources(sources, runtime._secrets.website_auth(), &runtime.shutdown)
        .await
        .map_err(|_| boundary::CommandError::new("catalog_failed"))
}

#[cfg(not(feature = "boundary-probe"))]
#[tauri::command]
async fn games_cover(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<tauri::ipc::Response, boundary::CommandError> {
    let catalog = catalog_for(&webview, &runtime)?;
    let (id, width) = boundary::validate_cover(request.body())?;
    let _guard = runtime.maintenance.read().await;
    let _session = runtime
        .license
        .session()
        .await
        .map_err(|_| boundary::CommandError::new("license_required"))?;
    let failure = || boundary::CommandError::new("cover_unavailable");
    let db = catalog.clone();
    let source = tauri::async_runtime::spawn_blocking(move || db.read(|store| store.lookup(&[id])))
        .await
        .map_err(|_| failure())?
        .map_err(|_| failure())?
        .pop()
        .and_then(|card| card.library_capsule)
        .ok_or_else(failure)?;
    let url = tauri::Url::parse(&source).map_err(|_| failure())?;
    if url.scheme() != "https"
        || url.port().is_some()
        || !matches!(
            url.host_str(),
            Some("shared.steamstatic.com" | "cdn.akamai.steamstatic.com")
        )
    {
        return Err(failure());
    }
    let path = catalog
        .assets
        .cover(id, &url, width)
        .await
        .map_err(|_| failure())?;
    let bytes = tauri::async_runtime::spawn_blocking(move || std::fs::read(path))
        .await
        .map_err(|_| failure())?
        .map_err(|_| failure())?;
    Ok(tauri::ipc::Response::new(bytes))
}

#[cfg(not(feature = "boundary-probe"))]
#[tauri::command]
async fn browse(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<serde_json::Value, boundary::CommandError> {
    use nexaplay_runtime::catalog::browse::{Request, rich};
    let url = webview
        .url()
        .map_err(|_| boundary::CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    let query = boundary::validate_browse(request.body())?;
    let _guard = runtime.maintenance.read().await;
    let session = runtime
        .license
        .session()
        .await
        .map_err(|_| boundary::CommandError::new("license_required"))?;
    let plan = session.ok_or_else(|| boundary::CommandError::new("license_required"))?;
    let slot = runtime.catalog.clone();
    let profile = runtime.profile.clone();
    let failure = || boundary::CommandError::new("catalog_failed");
    if matches!(query, Request::Detail { .. }) {
        operations::refresh_online(&runtime);
    }
    if let Request::Rich { id } = query {
        let Some(base) = runtime.details.as_ref() else {
            return Ok(serde_json::Value::Null);
        };
        let catalog = catalog_for(&webview, &runtime)?;
        let data = catalog.detail(id, base).await.map_err(|_| failure())?;
        return Ok(data.map_or(serde_json::Value::Null, rich));
    }
    tauri::async_runtime::spawn_blocking(move || {
        let mut guard = slot.lock().map_err(|_| failure())?;
        if guard.is_none() {
            *guard = Some(Arc::new(
                CatalogRuntime::open(&profile, &locate_catalog_seed()).map_err(|_| failure())?,
            ));
        }
        let catalog = guard.as_ref().ok_or_else(failure)?.clone();
        drop(guard);
        catalog
            .read(|db| db.browse_for(&query, profile.root(), plan))
            .map_err(|e| {
                if e == nexaplay_runtime::catalog::CatalogError::PremiumRequired {
                    boundary::CommandError::new("premium_required")
                } else {
                    failure()
                }
            })
    })
    .await
    .map_err(|_| failure())?
}

fn locate_catalog_seed() -> PathBuf {
    #[cfg(feature = "lifecycle-probe")]
    if lifecycle_probe::games_active()
        || std::env::var("NEXAPLAY_LIFECYCLE_CASE").as_deref() == Ok("license")
    {
        return PathBuf::from(env!("CARGO_MANIFEST_DIR"))
            .join("../../.private/p03/poster-seed.sqlite");
    }
    if let Ok(exe) = std::env::current_exe() {
        let seed = exe.with_file_name("catalog").join("catalog_seed.sqlite");
        if seed.is_file() {
            return seed;
        }
    }
    // Development builds can run without bundled resources.
    PathBuf::from(env!("CARGO_MANIFEST_DIR"))
        .join("../../NexaPlay/data/catalog/catalog_seed.sqlite")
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
    let profile = Arc::new(select_profile(app)?);
    profile.initialize().map_err(|_| Failure::Profile)?;
    log.attach(&profile.logs()).map_err(|_| Failure::Log)?;
    log.record(Event::ProfileReady);
    // Wry shows its own English dialog in Release if window creation is
    // attempted without a runtime. Fail here so we show one recovery action.
    #[cfg(windows)]
    tauri::webview_version().map_err(|_| Failure::Webview)?;
    let mut secrets =
        private_config::RuntimeSecrets::load(&profile.config()).map_err(|_| Failure::Config)?;
    log.record(Event::ConfigReady);
    let sources =
        private_config::catalog_sources(&profile.config()).map_err(|_| Failure::Config)?;
    app.manage(RuntimeState {
        license: nexaplay_runtime::license::License::new(
            &profile,
            secrets.license.take(),
            cfg!(feature = "lifecycle-probe"),
        ),
        _secrets: secrets,
        lifecycle: Arc::clone(log),
        catalog: Arc::new(Mutex::new(None)),
        profile: profile.clone(),
        catalog_page: Mutex::new(Page::default()),
        details: sources.as_ref().and_then(|s| s.details.clone()),
        sources,
        refreshed: Default::default(),
        maintenance: Default::default(),
        shutdown: CancellationToken::new(),
        operation: Default::default(),
        online: Arc::new(nexaplay_runtime::operations::online::Catalog::fixture()),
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
    let builder =
        tauri::WebviewWindowBuilder::new(app, "main", tauri::WebviewUrl::App("index.html".into()));
    #[cfg(feature = "lifecycle-probe")]
    let builder = if lifecycle_probe::empty_active() {
        builder.on_web_resource_request(|request, response| {
            if matches!(request.uri().path(), "/" | "/index.html") {
                *response.body_mut() =
                    std::borrow::Cow::Borrowed(b"<!doctype html><title>Empty probe</title>");
                response.headers_mut().remove("content-length");
            }
        })
    } else if lifecycle_probe::games_active() {
        builder
            .initialization_script(include_str!("../../../tools/p03/startup.js"))
            .on_document_title_changed(|window, title| {
                if title.starts_with("P03-ready-") {
                    let _ = window.set_title(&title);
                }
            })
    } else {
        builder
    };
    // WebView2 starts its browser and GPU before build() returns.
    #[cfg(windows)]
    let budget = webview_budget::start(Arc::clone(log));
    let window = builder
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
    #[cfg(windows)]
    {
        webview_budget::observe(&window, budget);
        webview_memory::install(&window, log);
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
    let handler: fn(tauri::ipc::Invoke<tauri::Wry>) -> bool = tauri::generate_handler![
        shell_status,
        games_query,
        games_refresh,
        games_cover,
        account::account,
        sharing::sharing,
        operations::game_operation,
        browse
    ];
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
                    // The shell owns one window. Cancel any in-flight Games work on exit.
                    // The two-window boundary harness retains Tauri's default.
                    #[cfg(feature = "boundary-probe")]
                    let single_window = window.app_handle().webview_windows().len() == 1;
                    #[cfg(not(feature = "boundary-probe"))]
                    let single_window = true;
                    if single_window && window_log.begin_exit() {
                        window.state::<RuntimeState>().shutdown.cancel();
                        if let Ok(mut page) = window.state::<RuntimeState>().catalog_page.lock() {
                            page.leave();
                        }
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
