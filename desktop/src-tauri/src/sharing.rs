use super::{
    RuntimeState,
    boundary::{self, CommandError},
};
use nexaplay_runtime::{
    catalog::{CatalogError, browse::Selection},
    license::Plan,
    sharing::{self, Delivery, NativeReporter, Pin, Report, Source, Website},
};
use serde::Deserialize;
use serde_json::{Value, json};
use std::time::{SystemTime, UNIX_EPOCH};
use tauri::ipc::InvokeBody;

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct Envelope {
    schema_version: u8,
    request: Action,
}
#[derive(Deserialize)]
#[serde(
    deny_unknown_fields,
    rename_all = "camelCase",
    rename_all_fields = "camelCase",
    tag = "kind"
)]
enum Action {
    Notice {},
    Remember {
        confirmed: bool,
    },
    Snapshot {
        app_id: i32,
        selection: Selection,
    },
    Status {
        app_id: i32,
        selection: Selection,
        pin: Pin,
    },
    Report {
        app_id: i32,
        selection: Selection,
        pin: Pin,
        report: Report,
        confirmed: bool,
    },
}
fn parse(body: &InvokeBody) -> Result<Action, CommandError> {
    let invalid = || CommandError::new("invalid_payload");
    let InvokeBody::Json(value) = body else {
        return Err(invalid());
    };
    if value.to_string().len() > 8192 {
        return Err(invalid());
    }
    let input: Envelope = serde_json::from_value(value.clone()).map_err(|_| invalid())?;
    if input.schema_version != 1
        || matches!(
            &input.request,
            Action::Remember { confirmed: false }
                | Action::Report {
                    confirmed: false,
                    ..
                }
        )
        || matches!(&input.request,Action::Report{report,..} if !report.valid())
    {
        return Err(invalid());
    }
    Ok(input.request)
}
fn failed(e: CatalogError) -> CommandError {
    CommandError::new(match e {
        CatalogError::Cancelled => "stale_selection",
        CatalogError::PremiumRequired => "premium_required",
        _ => "sharing_unavailable",
    })
}
fn now() -> i64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default()
        .as_secs() as i64
}

#[tauri::command]
pub(super) async fn sharing(
    webview: tauri::Webview,
    request: tauri::ipc::Request<'_>,
    runtime: tauri::State<'_, RuntimeState>,
) -> Result<Value, CommandError> {
    let url = webview
        .url()
        .map_err(|_| CommandError::new("caller_denied"))?;
    boundary::authorize(webview.label(), &url, cfg!(debug_assertions))?;
    let action = parse(request.body())?;
    let _lock = runtime.maintenance.read().await;
    let active = runtime
        .license
        .session()
        .await
        .map_err(|_| CommandError::new("license_required"))?;
    let profile = runtime.profile.clone();
    let unavailable = || CommandError::new("sharing_unavailable");
    let (app, key, pin, report) = match action {
        Action::Notice {} | Action::Remember { .. } => {
            let remember = matches!(action, Action::Remember { .. });
            let show = tauri::async_runtime::spawn_blocking(move || {
                sharing::notice(profile.root(), remember, now())
            })
            .await
            .map_err(|_| unavailable())?
            .map_err(failed)?;
            return Ok(json!({"show":show}));
        }
        Action::Snapshot { app_id, selection } => (app_id, selection, None, None),
        Action::Status {
            app_id,
            selection,
            pin,
        } => (app_id, selection, Some(pin), None),
        Action::Report {
            app_id,
            selection,
            pin,
            report,
            ..
        } => (app_id, selection, Some(pin), Some(report)),
    };
    if *active != Some(Plan::Premium) {
        return Err(failed(CatalogError::PremiumRequired));
    }
    let catalog = runtime
        .catalog
        .lock()
        .map_err(|_| unavailable())?
        .clone()
        .ok_or_else(unavailable)?;
    let read = || {
        let db = catalog.clone();
        tauri::async_runtime::spawn_blocking(move || {
            db.read(|s| s.sharing_source(app, key, Plan::Premium))
        })
    };
    let source = read().await.map_err(|_| unavailable())?.map_err(failed)?;
    let site = if matches!(source, Source::Website { .. }) {
        let index = &runtime
            .sources
            .as_ref()
            .ok_or_else(unavailable)?
            .feeds
            .website_index;
        Some(
            Website::new(
                cfg!(feature = "lifecycle-probe"),
                index,
                runtime._secrets.website_auth(),
            )
            .map_err(failed)?,
        )
    } else {
        None
    };
    let snapshot = if let Some(site) = &site {
        let data = site.snapshot(app).await.map_err(failed)?;
        read().await.map_err(|_| unavailable())?.map_err(failed)?;
        data
    } else {
        Value::Null
    };
    let accounts = source.accounts(app, &snapshot).map_err(failed)?;
    let config = runtime._secrets.report_config();
    let Some(pin) = pin else {
        return Ok(
            json!({"website":site.is_some(),"sendReport":site.is_some()||config.is_some(),"accounts":accounts}),
        );
    };
    let account = accounts
        .iter()
        .find(|a| a.pin == pin)
        .ok_or_else(|| failed(CatalogError::Cancelled))?;
    let Some(report) = report else {
        return Ok(json!({"status":account.status}));
    };
    let (native, report) = if let Source::Native { quota_key, .. } = source {
        let reporter = config
            .map(|(token, chat)| {
                let index = &runtime
                    .sources
                    .as_ref()
                    .ok_or_else(unavailable)?
                    .feeds
                    .website_index;
                NativeReporter::new(cfg!(feature = "lifecycle-probe"), index, token, chat)
                    .map_err(failed)
            })
            .transpose()?;
        let profile = profile.clone();
        let (saved, r) = tauri::async_runtime::spawn_blocking(move || {
            sharing::save_report(profile.root(), &quota_key, &report, now()).map(|v| (v, report))
        })
        .await
        .map_err(|_| unavailable())?
        .map_err(failed)?;
        if reporter.is_none() || saved["status"] == "limited" {
            return Ok(saved);
        }
        (reporter, r)
    } else {
        (None, report)
    };

    let receipt = Delivery::new(site.is_some(), app, &pin, &report);
    let root = profile.clone();
    let (send, receipt) = tauri::async_runtime::spawn_blocking(move || {
        receipt.begin(root.root()).map(|send| (send, receipt))
    })
    .await
    .map_err(|_| unavailable())?
    .map_err(failed)?;
    if !send {
        return Ok(json!({"status":"delivered"}));
    }
    let result = if let Some(site) = site {
        site.report(app, &pin, &report).await
    } else {
        native
            .ok_or_else(unavailable)?
            .send(app, &pin, &report)
            .await
    }
    .map_err(failed)?;
    let delivered = result["status"] == "delivered";
    tauri::async_runtime::spawn_blocking(move || receipt.finish(profile.root(), delivered))
        .await
        .map_err(|_| unavailable())?
        .map_err(failed)?;
    Ok(result)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn caller_cannot_supply_origin_or_override_provider() {
        let accepts = |request| {
            parse(&InvokeBody::Json(
                json!({"schemaVersion":1,"request":request}),
            ))
            .is_ok()
        };
        let mut req = json!({"kind":"snapshot","appId":20,"selection":{"index":1,"generation":2}});
        assert!(accepts(req.clone()));
        for name in [
            "origin",
            "url",
            "provider",
            "username",
            "plan",
            "guardRequired",
        ] {
            req[name] = json!("x");
            assert!(!accepts(req.clone()));
            req.as_object_mut().unwrap().remove(name);
        }
        assert!(!accepts(json!({"kind":"remember","confirmed":false})));
        assert!(!accepts(json!({"kind":"snapshot","appId":20})));
        assert!(!accepts(json!({"kind":"notice","extra":"x"})));
    }
}
