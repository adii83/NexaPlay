use super::{
    RuntimeState,
    boundary::{self, CommandError},
};
use nexaplay_runtime::{
    catalog::browse::Selection,
    operations::{self, Action, Error, Status, bypass, online},
};
use serde::{Deserialize, Serialize};
use std::sync::{
    Arc,
    atomic::{AtomicU8, Ordering},
};
use tauri::ipc::{InvokeBody, JavaScriptChannelId};

#[derive(Deserialize)]
#[serde(untagged)]
enum Task {
    Steam(Action),
    Online(Online),
    Bypass(Bypass),
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Bypass {
    bypass: Selection,
    id: i32,
    progress: JavaScriptChannelId,
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Online {
    online: online::Request,
    id: u32,
    progress: JavaScriptChannelId,
}
#[derive(Serialize)]
#[serde(untagged)]
pub(super) enum ResultData {
    Steam(Status),
    Online(online::Outcome),
    Bypass(bypass::Report),
}

fn report_progress(
    webview: tauri::Webview,
    channel: JavaScriptChannelId,
) -> impl Fn(u8) + Send + Sync {
    let progress = channel.channel_on::<_, u8>(webview);
    let previous = AtomicU8::new(0);
    move |percent: u8| {
        if percent > previous.fetch_max(percent, Ordering::Relaxed) {
            let _ = progress.send(percent);
        }
    }
}

fn check_permission(token: &nexaplay_runtime::sources::CancellationToken) -> Result<(), Error> {
    use std::process::{Command, Stdio};
    let exe = std::env::current_exe()?.with_file_name("nexaplay-helper.exe");
    let mut command = Command::new(exe);
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        command.creation_flags(0x08000000);
    }
    let mut child = command
        .arg(if cfg!(feature = "lifecycle-probe") {
            "--local"
        } else {
            "--probe"
        })
        .stdin(Stdio::null())
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .spawn()?;
    let start = std::time::Instant::now();
    loop {
        if let Some(status) = child.try_wait()? {
            return match status.code() {
                Some(0) => Ok(()),
                Some(3) => Err(Error::Declined),
                _ => Err(Error::Access),
            };
        }
        if token.is_cancelled() || start.elapsed().as_secs() >= 120 {
            let _ = child.kill();
            let _ = child.wait();
            return Err(if token.is_cancelled() {
                Error::Cancelled
            } else {
                Error::Timeout
            });
        }
        std::thread::sleep(std::time::Duration::from_millis(40));
    }
}

pub(super) fn refresh_online(runtime: &RuntimeState) {
    let catalog = runtime.online.clone();
    let profile = runtime.profile.clone();
    let token = runtime.shutdown.clone();
    tauri::async_runtime::spawn(async move {
        let _ = catalog.refresh(&profile, &token).await;
    });
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct Envelope {
    schema_version: u8,
    job: u32,
    request: Option<Task>,
    cancel: Option<bool>,
}
fn parse(body: &InvokeBody) -> Result<Envelope, CommandError> {
    let invalid = || CommandError::new("invalid_payload");
    let InvokeBody::Json(value) = body else {
        return Err(invalid());
    };
    if value.to_string().len() > 1024 {
        return Err(invalid());
    }
    let e: Envelope = serde_json::from_value(value.clone()).map_err(|_| invalid())?;
    if e.schema_version != 1
        || e.job == 0
        || !matches!((&e.request, e.cancel), (None, Some(true)) | (Some(_), None))
    {
        return Err(invalid());
    }
    Ok(e)
}
fn error(e: Error) -> CommandError {
    CommandError::new(match e {
        Error::Installed => "installed",
        Error::NotInstalled => "not_installed",
        Error::Modified => "modified",
        Error::RateLimited => "rate_limited",
        Error::Cancelled => "cancelled",
        Error::Busy => "busy",
        Error::Source => "unavailable",
        Error::Locked => "locked",
        Error::Timeout | Error::Pending | Error::Recovery => "pending",
        Error::Access | Error::Declined => "denied",
        _ => "failed",
    })
}
#[tauri::command]
pub(super) async fn game_operation(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<Option<ResultData>, CommandError> {
    let url = webview
        .url()
        .map_err(|_| CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    let envelope = parse(request.body())?;
    let busy = || CommandError::new("busy");
    let Some(action) = envelope.request else {
        let current = runtime.operation.lock().map_err(|_| busy())?;
        if let Some((id, token)) = current.as_ref()
            && *id == envelope.job
        {
            token.cancel();
            return Ok(None);
        }
        return Err(busy());
    };
    let _maintenance = runtime.maintenance.try_read().map_err(|_| busy())?;
    let active = runtime
        .license
        .session()
        .await
        .map_err(|_| CommandError::new("license_required"))?;
    let plan = active.ok_or_else(|| CommandError::new("license_required"))?;
    let catalog = runtime.catalog.lock().map_err(|_| busy())?.clone();
    let token = runtime.shutdown.child_token();
    {
        let mut slot = runtime.operation.lock().map_err(|_| busy())?;
        if slot.is_some() {
            return Err(busy());
        }
        *slot = Some((envelope.job, token.clone()));
    }
    let profile = runtime.profile.clone();
    let result = match action {
        Task::Steam(action) => {
            if matches!(action, Action::Startup {}) {
                refresh_online(&runtime);
            }
            tauri::async_runtime::spawn_blocking(move || operations::run(&profile, action, &token))
                .await
                .map_err(|_| CommandError::new("worker_failed"))
                .and_then(|r| r.map(ResultData::Steam).map_err(error))
        }
        Task::Bypass(task) => {
            let report = report_progress(webview, task.progress);
            tauri::async_runtime::spawn_blocking(move || {
                let db = catalog.ok_or_else(|| CommandError::new("stale_selection"))?;
                let package = db
                    .read(|s| s.bypass_package(task.id, task.bypass, plan))
                    .map_err(|e| match e {
                        nexaplay_runtime::catalog::CatalogError::PremiumRequired => {
                            CommandError::new("premium_required")
                        }
                        _ => CommandError::new("stale_selection"),
                    })?;
                Ok(ResultData::Bypass(bypass::run(
                    &profile,
                    &package,
                    &token,
                    report,
                    || check_permission(&token),
                    |base| {
                        std::fs::create_dir_all(base)?;
                        rfd::FileDialog::new()
                            .set_directory(base)
                            .set_title("Pilih subfolder game di folder uji")
                            .pick_folder()
                            .ok_or(Error::Cancelled)
                    },
                )))
            })
            .await
            .unwrap_or_else(|_| Err(CommandError::new("worker_failed")))
        }
        Task::Online(task) => {
            let report = Arc::new(report_progress(webview, task.progress));
            online::execute(
                profile,
                &runtime.online,
                task.id,
                task.online,
                token,
                report,
            )
            .await
            .map(ResultData::Online)
            .map_err(|e| match e {
                Error::Recovery => CommandError::new("recovery"),
                Error::Timeout => CommandError::new("timeout"),
                _ => error(e),
            })
        }
    };
    *runtime.operation.lock().map_err(|_| busy())? = None;
    result.map(Some)
}
#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    #[test]
    fn no_paths_or_mixed_actions() {
        for request in [
            json!({"kind":"restart","path":"outside"}),
            json!({"kind":"add","id":-1}),
            json!({"kind":"games","enabled":true,"url":"file"}),
        ] {
            assert!(
                parse(&InvokeBody::Json(
                    json!({"schemaVersion":1,"job":1,"request":request})
                ))
                .is_err()
            )
        }
        assert!(
            parse(&InvokeBody::Json(
                json!({"schemaVersion":1,"job":1,"cancel":true,"request":{"kind":"startup"}})
            ))
            .is_err()
        );
    }
}
