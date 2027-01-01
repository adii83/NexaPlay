use crate::{category, sharing::Access};
use serde::Deserialize;
use serde_repr::Deserialize_repr;
use std::sync::Arc;

#[derive(Clone, Copy, Default, PartialEq, Eq, Deserialize_repr)]
#[repr(i32)]
pub enum GameCategory {
    #[default]
    Other = 0,
    Ubisoft,
    EA,
    Rockstar,
    PlayStation,
    Activision,
    SteamAccount,
    SteamSharing,
    Denuvo,
}

pub fn protection(base: bool, member: bool, runtime: Option<bool>) -> bool {
    runtime.unwrap_or(base || member)
}

#[derive(Default, Deserialize)]
#[serde(default, rename_all = "PascalCase")]
pub struct GameEntry {
    pub app_id: i32,
    pub name: String,
    pub developer: Option<String>,
    pub publisher: Option<String>,
    pub developers: Vec<String>,
    pub publishers: Vec<String>,
    pub price_normalized: i32,
    pub catalog_tier: Option<String>,
    pub protection: bool,
    pub library_capsule_url: Option<String>,
    pub header_image_url: Option<String>,
}

fn display(names: &[String], fallback: Option<&str>) -> String {
    if names.is_empty() {
        fallback.unwrap_or_default().to_owned()
    } else {
        names.join(", ")
    }
}

impl GameEntry {
    pub fn is_premium(&self) -> bool {
        let tier = self.catalog_tier.as_deref().unwrap_or_default();
        tier.eq_ignore_ascii_case("premium")
            || (tier.trim().is_empty() && self.price_normalized >= 135_000)
    }
    pub fn developer_display(&self) -> String {
        display(&self.developers, self.developer.as_deref())
    }
    pub fn publisher_display(&self) -> String {
        display(&self.publishers, self.publisher.as_deref())
    }
    pub fn popular_cover(&self) -> Option<&str> {
        [
            self.library_capsule_url.as_deref(),
            self.header_image_url.as_deref(),
        ]
        .into_iter()
        .flatten()
        .find(|s| !s.trim().is_empty())
    }
}

#[derive(Deserialize)]
#[serde(rename_all = "PascalCase")]
pub struct FixFile {
    pub part: i32,
    pub filename: String,
    #[serde(rename = "GDriveId")]
    pub drive_id: String,
    #[serde(rename = "GDriveUrl")]
    pub drive_url: String,
}

/// Backend projection. Credential material stays with the source adapter.
#[derive(Clone, Default, Deserialize)]
#[serde(default, rename_all = "PascalCase")]
pub struct FixEntry {
    pub app_id: i32,
    pub target_app_id: Option<i32>,
    pub title: Option<String>,
    pub publisher: String,
    pub category: GameCategory,
    pub poster_url: Option<String>,
    pub is_premium: bool,
    pub has_denuvo: bool,
    pub requires_third_party: bool,
    pub protection_override: Option<bool>,
    pub uses_steam_sharing_website: bool,
    pub sharing_app_access: Option<Arc<Access>>,
    pub account_label: Option<String>,
    pub aktivasi_offline: bool,
    pub dapatkan_kode: bool,
    pub exe_hint: Option<String>,
    pub launch_option: Option<String>,
    pub use_shortcut: bool,
    pub files: Arc<[FixFile]>,
}

impl FixEntry {
    pub fn effective_target_app_id(&self) -> i32 {
        self.target_app_id.unwrap_or(self.app_id)
    }
    pub fn is_steam_type(&self) -> bool {
        matches!(
            self.category,
            GameCategory::SteamAccount | GameCategory::SteamSharing
        )
    }
    pub fn matches_category(&self, id: &str) -> bool {
        let group = if self.requires_third_party {
            category::THIRD_PARTY
        } else if self.has_denuvo {
            category::BYPASS
        } else {
            category::ACCOUNT
        };
        self.is_steam_type() && id.eq_ignore_ascii_case(group)
    }
    pub fn has_popular_cover(&self) -> bool {
        self.poster_url
            .as_deref()
            .is_some_and(|s| !s.trim().is_empty() && s != "NO CONTENT")
    }
    pub fn has_account_label(&self) -> bool {
        self.account_label.as_deref().is_some_and(|s| !s.is_empty())
    }
    pub fn show_steam_sharing_badge(&self) -> bool {
        self.category == GameCategory::SteamSharing
    }
    pub fn is_app_id_only(&self) -> bool {
        if self.has_popular_cover() {
            return false;
        }
        let title = self.title.as_deref().unwrap_or_default();
        let label = format!("App {}", self.app_id);
        let prefix = format!("{label} · ");
        title.trim().is_empty()
            || title.trim().eq_ignore_ascii_case(&label)
            || title.trim() == self.app_id.to_string()
            || (self.sharing_app_access.is_some()
                && title
                    .get(..prefix.len())
                    .is_some_and(|s| s.eq_ignore_ascii_case(&prefix)))
    }
    pub fn copy_for_listing(&self, poster_url: Option<String>, is_premium: bool) -> Self {
        Self {
            poster_url,
            is_premium,
            ..self.clone()
        }
    }
    pub fn matches_app(&self, id: i32) -> bool {
        id > 0 && (self.app_id == id || !self.is_steam_type() && self.target_app_id == Some(id))
    }
}

pub fn find(entries: &[FixEntry], id: i32) -> Option<&FixEntry> {
    if id <= 0 {
        return None;
    }
    entries
        .iter()
        .find(|e| e.app_id == id)
        .or_else(|| entries.iter().find(|e| e.matches_app(id)))
}

#[derive(Debug, PartialEq, Eq, Deserialize_repr)]
#[repr(i32)]
pub enum Route {
    Unavailable,
    Bypass,
    SteamSharing,
}
#[derive(Debug, PartialEq, Eq)]
pub enum Step {
    ContinueAdd,
    ShowBypass,
    WarnSteamSharing,
    OpenSteamSharing,
    Unavailable,
}

impl Route {
    pub fn next_step(&self, denuvo: bool, adding: bool) -> Step {
        if adding && !denuvo {
            return Step::ContinueAdd;
        }
        match self {
            Self::Bypass if adding => Step::ContinueAdd,
            Self::Bypass => Step::ShowBypass,
            Self::SteamSharing if denuvo => Step::WarnSteamSharing,
            Self::SteamSharing => Step::OpenSteamSharing,
            Self::Unavailable => Step::Unavailable,
        }
    }
}

/// A source exposes ordered rows. Selection never merges duplicate accounts by AppID.
pub trait Listings {
    fn fixes(&self) -> &[FixEntry];
    fn steam(&self) -> &[FixEntry];
}

#[derive(Default)]
pub struct Snapshot {
    pub fixes: Vec<FixEntry>,
    pub steam: Vec<FixEntry>,
}
impl Listings for Snapshot {
    fn fixes(&self) -> &[FixEntry] {
        &self.fixes
    }
    fn steam(&self) -> &[FixEntry] {
        &self.steam
    }
}

pub fn resolve(source: &impl Listings, id: i32) -> (Route, Option<&FixEntry>) {
    if id > 0 {
        let mut packages = source.fixes().iter().filter(|e| !e.is_steam_type());
        if let Some(entry) = packages
            .clone()
            .find(|e| e.app_id == id)
            .or_else(|| packages.find(|e| e.target_app_id == Some(id)))
        {
            return (Route::Bypass, Some(entry));
        }
        if let Some(entry) = source
            .steam()
            .iter()
            .find(|e| e.is_steam_type() && e.app_id == id)
        {
            return (Route::SteamSharing, Some(entry));
        }
    }
    (Route::Unavailable, None)
}
