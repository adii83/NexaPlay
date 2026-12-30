//! Offline records are candidates for online validation, never entitlements.
mod development;
mod store;
use crate::sources::CancellationToken;
use nexaplay_profile::MigrationProfile;
use reqwest::{Client, redirect::Policy};
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};

use std::{
    path::PathBuf,
    sync::{Arc, Mutex},
    time::Duration,
};
use tokio::sync::{RwLock, RwLockReadGuard};
use url::Url;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum Status {
    Unknown,
    Invalid,
    Banned,
    Reset,
    NotFound,
    DeviceMismatch,
    Offline,
    NetworkError,
    Storage,
    Unavailable,
    Cancelled,
    Busy,
    WrongPlan,
}
type Result<T> = std::result::Result<T, Status>;

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
pub enum Plan {
    Standard,
    Premium,
}
impl Plan {
    fn label(self) -> &'static str {
        match self {
            Self::Premium => "Premium",
            Self::Standard => "Standard",
        }
    }
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
pub struct Config {
    pub url: Url,
    pub anon_key: String,
    pub store_secret: String,
}
impl Config {
    pub fn valid(&self, fixture: bool) -> bool {
        let url = &self.url;
        let origin = if fixture {
            url.scheme() == "http" && url.host_str() == Some("127.0.0.1") && url.port().is_some()
        } else {
            url.scheme() == "https"
                && url.host_str().is_some_and(|v| v.ends_with(".supabase.co"))
                && url.port().is_none()
        };
        origin
            && url.username().is_empty()
            && url.password().is_none()
            && url.path() == "/"
            && url.query().is_none()
            && url.fragment().is_none()
            && [&self.anon_key, &self.store_secret].iter().all(|s| {
                !s.trim().is_empty() && s.len() <= 4096 && !s.chars().any(char::is_control)
            })
    }
}

fn device_id(cpu: &str, board: &str, uuid: &str) -> String {
    fn part<'a>(s: &'a str, fallback: &'a str) -> &'a str {
        if s.trim().is_empty() {
            fallback
        } else {
            s.trim()
        }
    }
    let raw = format!(
        "{}|{}|{}",
        part(cpu, "missing_cpu"),
        part(board, "missing_mb"),
        part(uuid, "missing_uuid")
    );
    crate::catalog_update::hex_digest(raw.as_bytes())
}
#[cfg(windows)]
fn hardware() -> String {
    use std::collections::HashMap;
    let wmi = wmi::WMIConnection::new().ok();
    let first = |class: &str, field: &str| {
        let Some(db) = &wmi else { return String::new() };
        let query = format!("SELECT {field} FROM {class}");
        db.raw_query::<HashMap<String, wmi::Variant>>(&query)
            .ok()
            .and_then(|rows| rows.into_iter().next())
            .and_then(|mut row| match row.remove(field) {
                Some(wmi::Variant::String(s)) => Some(s),
                _ => None,
            })
            .unwrap_or_default()
    };
    device_id(
        &first("Win32_Processor", "ProcessorId"),
        &first("Win32_BaseBoard", "SerialNumber"),
        &first("Win32_ComputerSystemProduct", "UUID"),
    )
}
#[cfg(not(windows))]
fn hardware() -> String {
    device_id("", "", "")
}

fn valid_key(key: &str) -> bool {
    !key.trim().is_empty() && key.len() <= 256 && !key.chars().any(char::is_control)
}
fn standard_key(key: &str) -> bool {
    let parts = key.split('-').collect::<Vec<_>>();
    parts.len() == 5
        && parts[0] == "NXP"
        && parts[1..].iter().all(|s| {
            s.len() == 4
                && s.bytes()
                    .all(|b| b.is_ascii_uppercase() || b.is_ascii_digit())
        })
}

fn response(body: &[u8]) -> Result<Plan> {
    let data: Value = serde_json::from_slice(body).map_err(|_| Status::NetworkError)?;
    if !data.is_object() {
        return Err(Status::NetworkError);
    }
    let field = |name: &str| match &data[name] {
        Value::Null => Ok(""),
        Value::String(s) => Ok(s.as_str()),
        _ => Err(Status::NetworkError),
    };
    let plan = field("plan")?;
    let message = if data.get("message").is_some() {
        field("message")?
    } else {
        field("reason")?
    }
    .to_lowercase();
    match field("status")? {
        "success" if plan.eq_ignore_ascii_case("premium") => Ok(Plan::Premium),
        "success" => Ok(Plan::Standard),
        "error" if message.contains("banned") => Err(Status::Banned),
        "error" if message.contains("not_found") || message.contains("license tidak ditemukan") => {
            Err(Status::NotFound)
        }
        "error" if message.contains("wrong_device") || message.contains("device berbeda") => {
            Err(Status::DeviceMismatch)
        }
        "error" if message.contains("reset") => Err(Status::Reset),
        _ => Err(Status::Invalid),
    }
}
async fn validate(config: &Config, key: &str, device: &str) -> Result<Plan> {
    let map = |e: reqwest::Error| {
        if e.is_timeout() {
            Status::Offline
        } else {
            Status::NetworkError
        }
    };
    let url = config
        .url
        .join("/rest/v1/rpc/activate_license")
        .map_err(|_| Status::Unavailable)?;
    let client = Client::builder()
        .redirect(Policy::none())
        .timeout(Duration::from_secs(10))
        .build()
        .map_err(map)?;
    let mut reply = client
        .post(url)
        .header("apikey", &config.anon_key)
        .bearer_auth(&config.anon_key)
        .header("Prefer", "return=representation")
        .header("Content-Type", "application/json")
        .body(json!({"p_license_key":key,"p_device_id":device}).to_string())
        .send()
        .await
        .map_err(map)?;
    if !reply.status().is_success() {
        return Err(Status::Invalid);
    }
    let mut bytes = Vec::new();
    while let Some(chunk) = reply.chunk().await.map_err(map)? {
        if bytes.len() + chunk.len() > 65536 {
            return Err(Status::NetworkError);
        }
        bytes.extend_from_slice(&chunk);
    }
    response(&bytes)
}

pub struct License {
    config: Option<Arc<Config>>,
    store: store::Store,
    fixture: bool,
    standard: bool,
    key_path: Option<PathBuf>,
    session: RwLock<Option<Plan>>,
    operation: Mutex<Option<CancellationToken>>,
}
impl License {
    pub fn new(profile: &MigrationProfile, config: Option<Config>, fixture: bool) -> Self {
        let standard = cfg!(debug_assertions)
            && std::env::var("NEXAPLAY_LICENSE_PROFILE")
                .is_ok_and(|v| v.eq_ignore_ascii_case("standard"));
        Self {
            config: config.filter(|c| c.valid(fixture)).map(Arc::new),
            store: store::Store::new(profile.root(), standard),
            fixture,
            standard,
            key_path: if standard {
                std::env::var_os("NEXAPLAY_STANDARD_KEY_FILE").map(PathBuf::from)
            } else {
                None
            },
            session: RwLock::new(None),
            operation: Mutex::new(None),
        }
    }
    pub fn standard(&self) -> bool {
        self.standard
    }
    pub async fn session(&self) -> Result<RwLockReadGuard<'_, Option<Plan>>> {
        let active = self.session.read().await;
        if active.is_none() {
            return Err(Status::Unknown);
        }
        Ok(active)
    }
    pub fn cancel(&self) {
        if let Ok(op) = self.operation.lock()
            && let Some(token) = op.as_ref()
        {
            token.cancel()
        }
    }
    pub async fn verify(
        &self,
        submitted: Option<String>,
        shutdown: &CancellationToken,
    ) -> Result<Plan> {
        let mut session = self.session.try_write().map_err(|_| Status::Busy)?;
        if let Some(plan) = *session {
            return Ok(plan);
        }
        let token = shutdown.child_token();
        *self.operation.lock().map_err(|_| Status::Storage)? = Some(token.clone());
        let result = self.check(submitted, &token).await;
        *self.operation.lock().map_err(|_| Status::Storage)? = None;
        if token.is_cancelled() {
            return Err(Status::Cancelled);
        }
        *session = result.as_ref().ok().copied();
        result
    }
    async fn check(&self, submitted: Option<String>, cancel: &CancellationToken) -> Result<Plan> {
        let config = self.config.clone().ok_or(Status::Unavailable)?;
        let secret = config.clone();
        let store = self.store.clone();
        let standard = self.standard;
        let fixture = self.fixture;
        let path = self.key_path.clone();
        let prepare = tokio::task::spawn_blocking(move || {
            let input = if standard {
                if submitted.is_some() {
                    return Err(Status::Invalid);
                }
                let key = store::read(&path.ok_or(Status::Invalid)?)?
                    .ok_or(Status::Invalid)?
                    .to_ascii_uppercase();
                if !standard_key(&key) {
                    return Err(Status::Invalid);
                }
                Some(key)
            } else {
                submitted.map(|k| k.trim().to_uppercase())
            };
            let record = if input.is_none() || standard {
                store.load(&secret.store_secret)?
            } else {
                None
            };
            let key = input
                .or_else(|| record.as_ref().map(|r| r.license_key.clone()))
                .ok_or(Status::Unknown)?;
            if !valid_key(&key) {
                return Err(Status::Invalid);
            }
            let device = store.device(|| {
                if fixture {
                    device_id("CPU-06", "", "UUID-06")
                } else {
                    hardware()
                }
            })?;
            let existing = record.as_ref().is_some_and(|r| r.license_key == key);
            if existing
                && let Some(saved) = record.and_then(|r| r.device_id)
                && !saved.trim().is_empty()
                && saved != device
            {
                return Err(Status::DeviceMismatch);
            }
            Ok((key, device, existing))
        });
        let (key, device, existing) = tokio::select! {
            biased;
            _=cancel.cancelled()=>return Err(Status::Cancelled),
            result=prepare=>result.map_err(|_|Status::Storage)??,
        };
        let result = tokio::select! {
            biased;
            _=cancel.cancelled()=>return Err(Status::Cancelled),
            result=validate(&config,&key,&device)=>result,
        };
        let store = self.store.clone();
        let token = cancel.clone();
        tokio::task::spawn_blocking(move || {
            if token.is_cancelled() {
                return Err(Status::Cancelled);
            }
            match result {
                Ok(Plan::Premium) if standard => Err(Status::WrongPlan),
                Ok(plan) => {
                    store.save(&config.store_secret, key, device, plan)?;
                    Ok(plan)
                }
                Err(status) => {
                    if existing
                        && matches!(status, Status::Banned | Status::Reset | Status::NotFound)
                    {
                        store.delete()?;
                    }
                    Err(status)
                }
            }
        })
        .await
        .map_err(|_| Status::Storage)?
    }
    pub async fn logout(&self, reset: bool) -> Result<()> {
        self.cancel();
        let mut session = self.session.write().await;
        let store = self.store.clone();
        tokio::task::spawn_blocking(move || if reset { store.reset() } else { store.delete() })
            .await
            .map_err(|_| Status::Storage)??;
        *session = None;
        Ok(())
    }
}
#[cfg(test)]
mod tests;
