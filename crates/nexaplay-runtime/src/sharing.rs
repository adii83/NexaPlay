//! Sharing metadata is projected at the backend. No raw account or service secrets in IPC.
use crate::catalog::CatalogError;
use nexaplay_core::{catalog::FixEntry, sharing::native_reference};
use rusqlite::{Connection, OptionalExtension, TransactionBehavior, params};
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{collections::HashSet, path::Path, time::Duration};
use uuid::Uuid;

type Result<T> = std::result::Result<T, CatalogError>;
const INVALID: CatalogError = CatalogError::InvalidSchema;
fn id(v: &Value) -> Option<String> {
    let s = v.as_str()?;
    let parsed = Uuid::parse_str(s).ok()?;
    (s.len() == 36 && !parsed.is_nil()).then(|| parsed.to_string())
}
/// A valid v1 response replaces the legacy ID feed, including when empty.
pub(crate) fn cards(root: Value) -> Result<Value> {
    let legacy = root.is_array();
    let rows = if legacy {
        root.as_array()
    } else if root["api_version"] == 1 {
        root["cards"].as_array()
    } else {
        None
    }
    .ok_or(INVALID)?;
    if rows.len() > 20000 {
        return Err(INVALID);
    }
    let mut seen = HashSet::new();
    let mut cards = vec![];
    for row in rows {
        let number = if legacy && row.is_number() {
            row
        } else {
            &row["appid"]
        };
        let app = i32::try_from(number.as_u64().ok_or(INVALID)?).map_err(|_| INVALID)?;
        if app <= 0 {
            return Err(INVALID);
        }
        if row.is_number() {
            if seen.insert((app, None, None)) {
                cards.push(json!(app))
            }
            continue;
        }
        let access = id(&row["access_id"]).ok_or(INVALID)?;
        let account = match row.get("account_id").ok_or(INVALID)? {
            Value::Null => None,
            v => Some(id(v).ok_or(INVALID)?),
        };
        if !row["category"].is_null()
            && !matches!(
                row["category"].as_str(),
                Some("regular" | "third-party" | "denuvo")
            )
        {
            return Err(INVALID);
        }
        if seen.insert((app, Some(access.clone()), account.clone())) {
            cards.push(json!({"appid":app,"access_id":access,"account_id":account,"category":row["category"]}));
        }
    }
    Ok(Value::Array(cards))
}

#[derive(Clone)]
pub enum Source {
    Native {
        account: Account,
        quota_key: String,
    },
    Website {
        access: String,
        account: Option<String>,
    },
}

#[derive(Clone, Serialize, Deserialize, PartialEq, Eq, Debug)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
pub struct Pin {
    pub access_id: String,
    pub account_id: String,
    pub revision: u64,
}
#[derive(Clone, Serialize)]
pub struct Account {
    pub pin: Pin,
    pub platform: String,
    pub status: &'static str,
}
fn status(code: &Value) -> &'static str {
    if code["required"] == false {
        "not_required"
    } else if code["expired"] == true || code["status"] == "expired" {
        "expired"
    } else if code["available"] == true {
        "required"
    } else {
        "unavailable"
    }
}
impl Source {
    pub(crate) fn website(row: &Value) -> Option<Self> {
        Some(Self::Website {
            access: id(&row["access_id"])?,
            account: id(&row["account_id"]),
        })
    }
    pub(crate) fn native(game: &FixEntry, row: &Value) -> Option<Self> {
        let name = row["username"].as_str()?.trim();
        if name.is_empty() {
            return None;
        }
        let reference = native_reference(game, Some(name))?;
        let pin = Pin {
            access_id: reference.access_id?,
            account_id: reference.account_id?,
            revision: 1,
        };
        let status = if row["dapatkan_kode"] == false {
            "not_required"
        } else {
            "unavailable"
        };
        Some(Self::Native {
            account: Account {
                pin,
                platform: "Steam".into(),
                status,
            },
            quota_key: crate::catalog_update::hex_digest(name.to_lowercase().as_bytes()),
        })
    }
    pub fn accounts(&self, appid: i32, data: &Value) -> Result<Vec<Account>> {
        let Self::Website { access, account } = self else {
            if let Self::Native { account, .. } = self {
                return Ok(vec![account.clone()]);
            }
            return Err(INVALID);
        };
        if data["api_version"] != 1 || data["appid"] != appid {
            return Err(INVALID);
        }
        let mut rows = data["accesses"]
            .as_array()
            .ok_or(INVALID)?
            .iter()
            .filter(|r| id(&r["access_id"]).as_ref() == Some(access));
        let items = rows.next().ok_or(CatalogError::Cancelled)?["accounts"]
            .as_array()
            .ok_or(INVALID)?;
        if rows.next().is_some() || items.len() > 64 {
            return Err(INVALID);
        }
        let mut seen = HashSet::new();
        let mut primary = None;
        let mut linked = vec![];
        for row in items {
            let account_id = id(&row["account_id"]).ok_or(INVALID)?;
            if !seen.insert(account_id.clone()) {
                return Err(INVALID);
            }
            let platform = row["platform"].as_str().ok_or(INVALID)?;
            let steam = platform == "steam";
            if steam && account.as_ref().is_some_and(|key| *key != account_id) {
                continue;
            }
            if platform.is_empty()
                || platform.len() > 32
                || !platform
                    .bytes()
                    .all(|b| b.is_ascii_alphanumeric() || b == b'-')
            {
                return Err(INVALID);
            }
            let revision = row["revision"]
                .as_u64()
                .filter(|v| (1..=9007199254740991).contains(v))
                .ok_or(INVALID)?;
            let item = Account {
                pin: Pin {
                    access_id: access.clone(),
                    account_id,
                    revision,
                },
                platform: match platform {
                    "steam" => "Steam",
                    "ea" => "EA",
                    "ubisoft" => "Ubisoft",
                    "rockstar" => "Rockstar",
                    "epic" => "Epic Games",
                    other => other,
                }
                .to_string(),
                status: status(&row["code"]),
            };
            if steam {
                if primary.replace(item).is_some() {
                    return Err(CatalogError::Cancelled);
                }
            } else {
                linked.push(item)
            }
        }
        let mut out = vec![primary.ok_or(CatalogError::Cancelled)?];
        out.extend(linked);
        Ok(out)
    }
}

const REMINDER: i64 = 48 * 3600;
fn db(root: &Path) -> Result<Connection> {
    let path = root.join("data/sharing.sqlite");
    match std::fs::symlink_metadata(&path) {
        Ok(m) if !m.is_file() => return Err(CatalogError::Io),
        Err(e) if e.kind() != std::io::ErrorKind::NotFound => return Err(CatalogError::Io),
        _ => (),
    }
    let conn = Connection::open(path).map_err(|_| CatalogError::Io)?;
    conn.busy_timeout(Duration::from_secs(3))
        .map_err(|_| CatalogError::Busy)?;
    conn.execute_batch("CREATE TABLE IF NOT EXISTS notice(version INTEGER PRIMARY KEY,accepted INTEGER NOT NULL);
 CREATE TABLE IF NOT EXISTS reports(request TEXT PRIMARY KEY,account TEXT NOT NULL,created INTEGER NOT NULL,reason TEXT NOT NULL,note TEXT NOT NULL);
 CREATE TABLE IF NOT EXISTS deliveries(request TEXT PRIMARY KEY,fingerprint TEXT NOT NULL,delivered INTEGER NOT NULL);
 CREATE INDEX IF NOT EXISTS reports_by_account ON reports(account,created);").map_err(|_|CatalogError::Io)?;
    Ok(conn)
}
pub fn reset_notice(root: &Path) -> Result<()> {
    db(root)?
        .execute("DELETE FROM notice", [])
        .map_err(|_| CatalogError::Io)?;
    Ok(())
}
pub fn notice(root: &Path, remember: bool, now: i64) -> Result<bool> {
    let conn = db(root)?;
    if remember {
        conn.execute("INSERT OR REPLACE INTO notice VALUES(1,?1)", [now])
            .map_err(|_| CatalogError::Io)?;
        return Ok(false);
    }
    let saved: Option<i64> = conn
        .query_row("SELECT accepted FROM notice WHERE version=1", [], |r| {
            r.get(0)
        })
        .optional()
        .map_err(|_| CatalogError::Io)?;
    Ok(saved.is_none_or(|v| !(0..REMINDER).contains(&now.saturating_sub(v))))
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
pub struct Report {
    pub request_id: String,
    pub reason: String,
    pub note: String,
}
impl Report {
    pub fn valid(&self) -> bool {
        Uuid::parse_str(&self.request_id)
            .is_ok_and(|v| !v.is_nil() && v.to_string() == self.request_id)
            && self.note.encode_utf16().count() <= 2000
            && matches!(
                self.reason.as_str(),
                "credentials_invalid"
                    | "guard_code_failed"
                    | "locked"
                    | "banned"
                    | "password_changed"
                    | "slow_response"
                    | "other"
            )
    }
}
/// Native outbox. One transaction serializes concurrent clicks and restart retries.
pub fn save_report(root: &Path, key: &str, report: &Report, now: i64) -> Result<Value> {
    if !report.valid() {
        return Err(INVALID);
    }
    let mut conn = db(root)?;
    let tx = conn
        .transaction_with_behavior(TransactionBehavior::Immediate)
        .map_err(|_| CatalogError::Busy)?;
    let err = |_: rusqlite::Error| CatalogError::Io;
    let existing = tx
        .query_row(
            "SELECT account=?2 AND reason=?3 AND note=?4 FROM reports WHERE request=?1",
            params![report.request_id, key, report.reason, report.note],
            |row| row.get::<_, bool>(0),
        )
        .optional()
        .map_err(err)?;
    if let Some(same) = existing {
        return if same {
            Ok(json!({"status":"saved"}))
        } else {
            Err(INVALID)
        };
    }
    let midnight = (now + 25200).div_euclid(86400) * 86400 - 25200;
    let (count, last): (i64, Option<i64>) = tx
        .query_row(
            "SELECT count(*) FILTER(WHERE created>=?2),max(created) FROM reports WHERE account=?1 AND created>=min(?2,?3)",
            params![key, midnight,now-300],
            |row| Ok((row.get(0)?, row.get(1)?)),
        )
        .map_err(err)?;
    let daily = if count >= 3 {
        midnight + 86400 - now
    } else {
        0
    };
    let wait = daily.max(last.map_or(0, |v| v + 300 - now));
    if wait > 0 {
        return Ok(json!({"status":"limited","retryAfterSeconds":wait}));
    }
    tx.execute(
        "INSERT INTO reports VALUES(?1,?2,?3,?4,?5)",
        params![report.request_id, key, now, report.reason, report.note],
    )
    .map_err(err)?;
    tx.commit().map_err(err)?;
    Ok(json!({"status":"saved"}))
}

/// Only the application backend chooses a site. No links or redirects from responses.
pub struct Website<'a> {
    base: url::Url,
    auth: Option<(&'a str, &'a str)>,
    client: reqwest::Client,
}
impl<'a> Website<'a> {
    pub fn new(fixture: bool, index: &url::Url, auth: Option<(&'a str, &'a str)>) -> Result<Self> {
        let base = if fixture {
            if index.scheme() != "http"
                || index.host_str() != Some("127.0.0.1")
                || index.port().is_none()
                || !index.username().is_empty()
                || index.password().is_some()
            {
                return Err(INVALID);
            }
            index.join("/").map_err(|_| INVALID)?
        } else {
            url::Url::parse("https://sharing.nexaplayid.store/").map_err(|_| INVALID)?
        };
        let client = reqwest::Client::builder()
            .redirect(reqwest::redirect::Policy::none())
            .timeout(Duration::from_secs(6))
            .build()
            .map_err(|_| CatalogError::Download)?;
        Ok(Self {
            base,
            auth: if fixture { None } else { auth },
            client,
        })
    }
    async fn call(&self, path: &str, report: Option<(&Pin, &Report)>) -> Result<(u16, Value)> {
        let url = self.base.join(path).map_err(|_| INVALID)?;
        if url.origin() != self.base.origin() {
            return Err(INVALID);
        }
        let mut request = if let Some((pin, r)) = report {
            if !r.valid() {
                return Err(INVALID);
            }
            self.client
                .post(url)
                .header("Content-Type", "application/json")
                .header("Idempotency-Key", &r.request_id)
                .body(json!({"revision":pin.revision,"reason":r.reason,"note":r.note}).to_string())
        } else {
            self.client.get(url)
        };
        if let Some((user, pass)) = self.auth {
            request = request.basic_auth(user, Some(pass))
        }
        let reply = request.send().await.map_err(|_| CatalogError::Download)?;
        let code = reply.status().as_u16();
        if code == 409 {
            return Err(CatalogError::Cancelled);
        }
        if !matches!(code, 200 | 429) {
            return Err(CatalogError::Download);
        }
        let data = bounded_json(reply).await?;
        if data["api_version"] != 1 {
            return Err(INVALID);
        }
        Ok((code, data))
    }
    pub async fn snapshot(&self, app: i32) -> Result<Value> {
        let (code, data) = self
            .call(&format!("/api/app/v1/steam-sharing/{app}"), None)
            .await?;
        if code != 200 {
            return Err(CatalogError::Download);
        }
        Ok(data)
    }
    pub async fn report(&self, app: i32, pin: &Pin, r: &Report) -> Result<Value> {
        if id(&json!(pin.access_id)).is_none() || id(&json!(pin.account_id)).is_none() {
            return Err(INVALID);
        }
        let path = format!(
            "/api/app/v1/steam-sharing/{app}/accesses/{}/accounts/{}/report",
            pin.access_id, pin.account_id
        );
        let (code, data) = self.call(&path, Some((pin, r))).await?;
        match code {
            429 => Ok(
                json!({"status":"limited","retryAfterSeconds":data["retry_after_seconds"].as_u64().ok_or(INVALID)?}),
            ),
            200 if data["delivered"] == true => Ok(json!({"status":"delivered"})),
            _ => Err(CatalogError::Download),
        }
    }
}
mod delivery;
use delivery::bounded_json;
pub use delivery::{Delivery, NativeReporter};
#[cfg(test)]
mod tests;
