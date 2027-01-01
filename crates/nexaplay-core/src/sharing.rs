use crate::catalog::FixEntry;
use serde::{Deserialize, Serialize};
use sha2::{Digest, Sha256};
use url::Url;
use uuid::Uuid;

pub const ORIGIN: &str = "https://sharing.nexaplay.local";

pub fn is_origin(value: &str) -> bool {
    Url::parse(value).is_ok_and(|url| {
        url.scheme() == "https"
            && url.host_str() == Some("sharing.nexaplay.local")
            && url.port().is_none()
            && url.username().is_empty()
            && url.password().is_none()
            && url.path() == "/"
            && url.query().is_none()
            && url.fragment().is_none()
    })
}

#[derive(Deserialize, Serialize, PartialEq, Eq, Clone)]
#[serde(rename_all = "PascalCase")]
pub struct Access {
    pub origin: String,
    pub access_id: Option<String>,
    pub account_id: Option<String>,
    pub selected_access_id: Option<String>,
}

fn guid(value: &str) -> String {
    let hash = Sha256::digest(value.as_bytes());
    let mut bytes = [0; 16];
    bytes.copy_from_slice(&hash[..16]);
    Uuid::from_bytes_le(bytes).to_string()
}

pub fn native_reference(entry: &FixEntry, username: Option<&str>) -> Option<Access> {
    if !entry.is_steam_type() || entry.uses_steam_sharing_website || entry.app_id <= 0 {
        return None;
    }
    // Invariant .NET casing preserves dotted capital I and does not use contextual sigma.
    let mut key = format!("{}:", entry.app_id);
    for ch in username.unwrap_or_default().trim().chars() {
        if ch == 'İ' {
            key.push(ch);
        } else {
            key.extend(ch.to_lowercase());
        }
    }
    let access_id = Some(guid(&format!("access:{key}")));
    Some(Access {
        origin: ORIGIN.to_owned(),
        selected_access_id: access_id.clone(),
        access_id,
        account_id: Some(guid(&format!("account:{key}"))),
    })
}

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum Method {
    Native,
    Website,
}

#[derive(Clone, PartialEq, Eq)]
pub struct Selection {
    pub app_id: i32,
    pub access_id: Uuid,
    pub account_id: Uuid,
    pub revision: u64,
    pub method: Method,
}

pub trait AccountDetails {
    type Output;
    fn details(&self, pinned: &Selection) -> Self::Output;
}

/// Always pass the backend's current card to the adapter, after comparing all fields.
pub fn selected_details<P: AccountDetails>(
    provider: &P,
    current: &Selection,
    request: &Selection,
) -> Option<P::Output> {
    (current == request
        && current.app_id > 0
        && !current.access_id.is_nil()
        && !current.account_id.is_nil())
    .then(|| provider.details(current))
}
