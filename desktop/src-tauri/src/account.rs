use super::{
    RuntimeState,
    boundary::{self, CommandError},
    locate_catalog_seed,
};
use nexaplay_runtime::{license::Status, settings};
use serde::Deserialize;
use serde_json::{Value, json};
use tauri::ipc::InvokeBody;

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct Envelope {
    schema_version: u8,
    request: Action,
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields, tag = "kind", rename_all = "camelCase")]
enum Action {
    Startup {},
    Activate { key: String },
    Cancel {},
    Settings {},
    CheckUpdate {},
    Compact { enabled: bool },
    LoadGames {},
    ClearCache {},
    ClearData { confirmed: bool },
    Deactivate { confirmed: bool },
}
fn parse(body: &InvokeBody) -> Result<Action, CommandError> {
    let invalid = || CommandError::new("invalid_payload");
    let InvokeBody::Json(value) = body else {
        return Err(invalid());
    };
    if value.to_string().len() > boundary::MAX_PAYLOAD_BYTES {
        return Err(invalid());
    }
    let input: Envelope = serde_json::from_value(value.clone()).map_err(|_| invalid())?;
    if input.schema_version != 1
        || matches!(
            input.request,
            Action::ClearData { confirmed: false } | Action::Deactivate { confirmed: false }
        )
    {
        return Err(invalid());
    }
    Ok(input.request)
}
fn failed<T>(_: T) -> CommandError {
    CommandError::new("settings_failed")
}

#[tauri::command]
pub(super) async fn account(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<Value, CommandError> {
    let url = webview
        .url()
        .map_err(|_| CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    let action = parse(request.body())?;
    let license = &runtime.license;
    let profile = runtime.profile.clone();
    match action {
        Action::Startup {} | Action::Activate { .. } => {
            let key = if let Action::Activate { key } = action {
                Some(key)
            } else {
                None
            };
            let result = license.verify(key, &runtime.shutdown).await;
            return Ok(match result {
                Ok(plan) => json!({"status":"valid","plan":plan,"development":license.standard()}),
                Err(status) => json!({"status":status,"development":license.standard()}),
            });
        }
        Action::Cancel {} => {
            license.cancel();
            return Ok(json!({"status":Status::Cancelled}));
        }
        _ => (),
    }
    let _lock = runtime.maintenance.write().await;
    let active = license
        .session()
        .await
        .map_err(|_| CommandError::new("license_required"))?;
    let catalog = runtime.catalog.lock().map_err(failed)?.clone();
    match action {
        Action::Settings {} | Action::CheckUpdate {} => {
            let force = matches!(action, Action::CheckUpdate {});
            if force && !cfg!(feature = "lifecycle-probe") {
                let fetched = nexaplay_runtime::update::read_stable().await;
                if let Ok(manifest) = fetched {
                    let status = nexaplay_runtime::update::Status {
                        current: env!("CARGO_PKG_VERSION").into(),
                        checked: time::OffsetDateTime::now_utc().unix_timestamp(),
                        manifest,
                    };
                    if nexaplay_runtime::update::save_status(&profile, &status).is_err() {
                        return Err(CommandError::new("settings_failed"));
                    }
                }
            }
            let mut data = tauri::async_runtime::spawn_blocking(move || {
                let failed =
                    force && nexaplay_runtime::update::check_fixture(&profile, true).is_err();
                let mut data = settings::snapshot(&profile)?;
                data["updateFailed"] = json!(failed);
                data["catalogVersion"] =
                    json!(catalog.and_then(|c| c.read(settings::catalog_status).ok()));
                Ok::<_, nexaplay_runtime::catalog::CatalogError>(data)
            })
            .await
            .map_err(failed)?
            .map_err(failed)?;
            data["webview"] = json!(tauri::webview_version().ok());
            return Ok(data);
        }
        Action::Compact { enabled } => {
            tauri::async_runtime::spawn_blocking(move || settings::preferences(&profile, enabled))
                .await
                .map_err(failed)?
                .map_err(failed)?;
        }
        Action::LoadGames {} => {
            let sources = runtime
                .sources
                .as_ref()
                .ok_or_else(|| CommandError::new("no_sources"))?;
            catalog
                .ok_or_else(|| failed(()))?
                .reload_games(sources, runtime._secrets.website_auth(), &runtime.shutdown)
                .await
                .map_err(failed)?;
        }
        Action::ClearCache {} | Action::ClearData { .. } => {
            let reset = matches!(action, Action::ClearData { .. });
            let db = catalog.ok_or_else(|| failed(()))?;
            tauri::async_runtime::spawn_blocking(move || {
                db.assets.clear()?;
                if reset {
                    db.read(|store| store.reset_data(&locate_catalog_seed()))?;
                    settings::preferences(&profile, false)?;
                    nexaplay_runtime::sharing::reset_notice(profile.root())?;
                }
                Ok::<_, nexaplay_runtime::catalog::CatalogError>(())
            })
            .await
            .map_err(failed)?
            .map_err(failed)?;
            if reset {
                drop(active);
                license.logout(true).await.map_err(failed)?;
                runtime
                    .refreshed
                    .store(false, std::sync::atomic::Ordering::Release);
            }
        }
        Action::Deactivate { .. } => {
            drop(active);
            license.logout(false).await.map_err(failed)?;
            runtime
                .refreshed
                .store(false, std::sync::atomic::Ordering::Release);
        }
        _ => return Err(CommandError::new("invalid_payload")),
    }
    Ok(json!({"status":"ok"}))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn action_payload_has_no_path_origin_or_plan() {
        for request in [
            json!({"kind":"activate","key":"test","plan":"Premium"}),
            json!({"kind":"startup","url":"x"}),
            json!({"kind":"checkUpdate","url":"https://example.org"}),
            json!({"kind":"clearData","confirmed":false}),
            json!({"kind":"clearData","confirmed":true,"path":"x"}),
            json!({"kind":"deactivate"}),
            json!({"kind":"activate","key":"x".repeat(2048)}),
        ] {
            assert!(
                parse(&InvokeBody::Json(
                    json!({"schemaVersion":1,"request":request})
                ))
                .is_err()
            );
        }
    }
}
