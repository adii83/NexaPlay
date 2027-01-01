//! Read projections shared by Home, Library and detail. Source records and
//! account fields never cross IPC. A selection is scoped to a catalog generation.
use super::{CatalogError, CatalogStore, GameCard, mix64};
use crate::{feeds::FeedKind, sources::Result};
use nexaplay_core::{
    catalog::{FixEntry, GameCategory},
    category,
    search::normalize,
};
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{
    collections::{HashMap, HashSet},
    fs,
    path::Path,
};

mod media;
pub use media::rich;
mod library;
#[cfg(test)]
mod tests;
use library::Library;

#[derive(Deserialize)]
#[serde(tag = "kind", rename_all = "camelCase", deny_unknown_fields)]
pub enum Request {
    RecentArt {},
    Home {
        offset: u32,
        limit: u8,
    },
    Library {
        search: String,
        page: u32,
    },
    Bypass {
        category: String,
        search: String,
        standard: bool,
        premium: bool,
        page: u32,
        limit: u8,
        day: i32,
    },
    Detail {
        id: i32,
        selection: Option<Selection>,
    },
    Rich {
        id: i32,
    },
}

#[derive(Clone, Copy, Serialize, Deserialize, PartialEq)]
#[serde(deny_unknown_fields)]
pub struct Selection {
    generation: u64,
    index: usize,
}

struct Entry {
    data: FixEntry,
    package: Option<crate::operations::bypass::Package>,
    search: String,
    label: String,
    visible: bool,
    sharing: Option<crate::sharing::Source>,
}
pub(super) struct Index {
    generation: u64,
    entries: Vec<Entry>,
    order: Vec<usize>,
    recent: Vec<i32>,
    popular: Vec<i32>,
}

fn number(v: &Value) -> Option<i32> {
    v.as_i64()
        .and_then(|n| n.try_into().ok())
        .or_else(|| v.as_str()?.trim().parse().ok())
        .filter(|n| *n > 0)
}

fn parse_category(s: &str) -> GameCategory {
    use GameCategory::*;
    match s {
        "ubisoft" => Ubisoft,
        "ea" => EA,
        "rockstar" => Rockstar,
        "playstation" => PlayStation,
        "activision" => Activision,
        "denuvo" => Denuvo,
        "steam-account" => SteamAccount,
        "steam-sharing" => SteamSharing,
        "steam-sharing-third-party" => SteamSharing,
        "steam-sharing-akun" => SteamAccount,
        _ => Other,
    }
}

impl std::fmt::Debug for Index {
    fn fmt(&self, f: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        f.debug_struct("Index")
            .field("generation", &self.generation)
            .finish_non_exhaustive()
    }
}

impl Index {
    fn build(store: &CatalogStore, generation: u64) -> Result<Self> {
        let mut entries = Vec::new();
        let mut posters = HashMap::new();

        for source in [
            FeedKind::NewFix,
            FeedKind::FixGames,
            FeedKind::SteamGames,
            FeedKind::WebsiteIndex,
        ] {
            let Some(root) = store.feed(source)? else {
                continue;
            };
            let Some(rows) = root.get("games").unwrap_or(&root).as_array() else {
                continue;
            };
            let website = source == FeedKind::WebsiteIndex;
            let steam = source == FeedKind::SteamGames;
            let ids = rows
                .iter()
                .map(|v| {
                    number(if website {
                        v.get("appid").unwrap_or(v)
                    } else {
                        &v["appid"]
                    })
                })
                .collect::<Vec<_>>();
            let flags = store.listing_index(&ids.iter().flatten().copied().collect::<Vec<_>>())?;
            for (row, id) in rows.iter().zip(ids) {
                let Some(id) = id else { continue };
                let target_app_id = number(&row["target_appid"]);
                if source == FeedKind::FixGames
                    && !row["target_appid"].is_null()
                    && target_app_id.is_none()
                {
                    continue;
                }
                let local = flags.get(&id);
                let field = |k: &str| row[k].as_str().unwrap_or_default().trim();
                let mut label = field("category").to_ascii_lowercase();
                let manual = website.then(|| row["category"].as_str()).flatten();
                if website || steam && label != "steam-sharing" {
                    label = "steam-account".into()
                }
                if parse_category(&label) == GameCategory::Other {
                    label = "other".into()
                }
                let mut title = field("title").to_owned();
                if title.is_empty() {
                    title = local.map_or_else(|| format!("App {id}"), |v| v.name.clone())
                }
                let publisher = field("publisher").to_string();
                let poster = field("poster");
                let mut art = media::image(poster);
                if website {
                    art = posters.get(&id).cloned()
                }
                if steam && let Some(url) = &art {
                    posters.entry(id).or_insert_with(|| url.clone());
                }
                let protection = if website {
                    manual.map(|v| v == "denuvo")
                } else {
                    row["protection"].as_bool()
                };
                let data = FixEntry {
                    app_id: id,
                    target_app_id,
                    title: Some(title.clone()),
                    publisher: publisher.clone(),
                    category: parse_category(&label),
                    is_premium: row["premium"]
                        .as_bool()
                        .unwrap_or_else(|| local.is_some_and(|g| g.premium)),
                    has_denuvo: protection.unwrap_or_else(|| local.is_some_and(|g| g.has_denuvo)),
                    requires_third_party: manual.map_or_else(
                        || local.is_some_and(|g| g.requires_third_party),
                        |v| v == "third-party",
                    ),
                    uses_steam_sharing_website: website,
                    poster_url: art,
                    ..Default::default()
                };
                let sharing = if website {
                    crate::sharing::Source::website(row)
                } else if steam {
                    crate::sharing::Source::native(&data, row)
                } else {
                    None
                };
                entries.push(Entry {
                    package: if source == FeedKind::FixGames && !data.is_steam_type() {
                        crate::operations::bypass::Package::parse(&data, row)
                    } else {
                        None
                    },
                    sharing,
                    search: normalize(Some(&format!("{title} {publisher} {id}"))),
                    visible: source != FeedKind::NewFix
                        && (steam || website || !data.is_steam_type()),
                    data,
                    label,
                });
            }
        }
        let mut order: Vec<_> = (0..entries.len()).filter(|i| entries[*i].visible).collect();
        order.sort_by_cached_key(|i| {
            entries[*i]
                .data
                .title
                .as_deref()
                .unwrap_or_default()
                .replace(['®', '™', ':'], "")
                .trim()
                .to_uppercase()
        });
        let recent = store
            .feed_ids(FeedKind::NewFix)?
            .into_iter()
            .take(12)
            .collect();
        let mut popular = store.feed_ids(FeedKind::Popular)?;
        let known = store.listing_index(&popular)?;
        popular.retain(|id| known.contains_key(id));
        Ok(Self {
            generation,
            entries,
            order,
            recent,
            popular,
        })
    }

    fn card(&self, i: usize, base: Option<&GameCard>) -> Value {
        let e = &self.entries[i];
        let d = &e.data;
        json!({"appId":d.app_id,"target":d.target_app_id,"name":d.title,"publisher":d.publisher,
            "category":e.label,"premium":d.is_premium,"website":d.uses_steam_sharing_website,
            "poster":d.poster_url.as_ref().or_else(||base?.library_capsule.as_ref()),
            "selection":Selection{generation:self.generation,index:i},"hasPackage":e.package.is_some(),
            "hasDenuvo":d.has_denuvo,"thirdParty":d.requires_third_party})
    }
    fn home(&self, store: &CatalogStore, offset: usize, limit: usize) -> Result<Value> {
        let ids = self
            .popular
            .iter()
            .skip(offset)
            .take(limit)
            .copied()
            .collect::<Vec<_>>();
        let popular = store.lookup(&ids)?;
        let local = store.lookup(&self.recent)?;
        let recent = self
            .recent
            .iter()
            .map(|id| {
                let matches = |e: &Entry| e.data.app_id == *id;
                let selected = self.entries.iter().rposition(matches).or_else(|| {
                    self.entries
                        .iter()
                        .position(|e| !e.data.is_steam_type() && e.data.target_app_id == Some(*id))
                });
                let base = local.iter().find(|c| c.app_id == *id);
                match selected {
                    Some(i) => self.card(i, base),
                    None => basic(*id, base),
                }
            })
            .collect::<Vec<_>>();
        Ok(json!({"popular":popular,"total":self.popular.len(),"recent":recent}))
    }
    fn bypass(&self, store: &CatalogStore, request: &Request) -> Result<Value> {
        let Request::Bypass {
            category: group,
            search,
            standard,
            premium,
            page,
            limit,
            day,
        } = request
        else {
            unreachable!()
        };
        let steam = category::is_steam_category(Some(group));
        let query = normalize(Some(search));
        let mut found: Vec<_> = self
            .order
            .iter()
            .copied()
            .filter(|i| {
                let e = &self.entries[*i];
                let d = &e.data;
                let matches = if steam {
                    d.matches_category(group)
                } else {
                    !d.is_steam_type()
                        && (group == "all" || group == &e.label)
                        && if d.is_premium { *premium } else { *standard }
                };
                matches && e.search.contains(&query)
            })
            .collect();
        if group == category::ACCOUNT && query.is_empty() {
            found.sort_by_key(|i| {
                let d = &self.entries[*i].data;
                (
                    d.is_app_id_only(),
                    mix64(d.app_id as u64 ^ ((*day as u32 as u64) << 32)),
                    d.app_id,
                )
            });
        } else if steam {
            found.sort_by_key(|i| self.entries[*i].data.is_app_id_only())
        }
        let (page, pages, slice) = paginate(&found, *page, *limit as usize);
        let ids = slice
            .iter()
            .map(|i| self.entries[*i].data.app_id)
            .collect::<Vec<_>>();
        let local = store.lookup(&ids)?;
        let items = slice
            .iter()
            .map(|i| {
                self.card(
                    *i,
                    local
                        .iter()
                        .find(|c| c.app_id == self.entries[*i].data.app_id),
                )
            })
            .collect::<Vec<_>>();
        Ok(json!({"items":items,"total":found.len(),"page":page,"pages":pages}))
    }
    fn detail(
        &self,
        store: &CatalogStore,
        root: &Path,
        id: i32,
        selection: Option<Selection>,
        premium: bool,
    ) -> Result<Value> {
        let selected = if let Some(key) = selection {
            if key.generation != self.generation
                || self
                    .entries
                    .get(key.index)
                    .is_none_or(|e| e.data.app_id != id)
            {
                return Err(CatalogError::Cancelled);
            }
            if !premium && self.entries[key.index].data.is_steam_type() {
                return Err(CatalogError::PremiumRequired);
            }
            Some(key.index)
        } else {
            None
        };
        let local = store.lookup(&[id])?.pop();
        let mut row = basic(id, local.as_ref());
        let library = Library::scan(root)?;
        // Exact non-Steam route, target fallback, then sharing in source order.
        let mut matching: Vec<_> = self
            .entries
            .iter()
            .enumerate()
            .filter(|(_, e)| e.visible && e.data.matches_app(id))
            .collect();
        matching.sort_by_key(|(_, e)| (e.data.is_steam_type(), e.data.app_id != id));
        let routes = matching
            .into_iter()
            .map(|(i, _)| self.card(i, local.as_ref()))
            .collect::<Vec<_>>();
        let mut tutorial = "steam-account";
        if let Some(i) = selected {
            let d = &self.entries[i].data;
            row["entry"] = self.card(i, local.as_ref());
            let source = if d.uses_steam_sharing_website {
                self.entries
                    .iter()
                    .map(|e| &e.data)
                    .find(|x| {
                        x.app_id == id
                            && !x.uses_steam_sharing_website
                            && x.matches_category(category::BYPASS)
                    })
                    .unwrap_or(d)
            } else {
                d
            };
            if source.category == GameCategory::SteamSharing {
                tutorial = "steam-sharing"
            }
        }
        let protected = local.as_ref().is_some_and(|g| g.protection);
        let needs_premium = local.as_ref().is_some_and(|g| g.premium)
            || selected.is_some_and(|i| self.entries[i].data.is_premium);
        row["premiumRequired"] = json!(!premium && needs_premium);
        row["protectedSharing"] = json!(
            protected
                && routes.first().is_some_and(|r| r["category"]
                    .as_str()
                    .is_some_and(|s| s.starts_with("steam-")))
        );
        row["installed"] = json!(library.installed.contains(&id));
        row["applied"] = json!(library.applied.contains(&id));
        row["routes"] = json!(routes);
        row["tutorial"] = media::tutorial(root, id, tutorial);
        Ok(row)
    }
}

fn basic(id: i32, base: Option<&GameCard>) -> Value {
    base.map_or_else(
        || json!({"appId":id,"name":format!("App {id}")}),
        |v| json!(v),
    )
}
fn paginate<T>(items: &[T], page: u32, limit: usize) -> (usize, usize, &[T]) {
    let size = limit.clamp(1, 120);
    let pages = items.len().div_ceil(size).max(1);
    let page = (page as usize).clamp(1, pages);
    (
        page,
        pages,
        &items[(page - 1) * size..items.len().min(page * size)],
    )
}

impl CatalogStore {
    #[cfg(test)]
    fn browse(&self, request: &Request, root: &Path) -> Result<Value> {
        self.browse_for(request, root, crate::license::Plan::Premium)
    }
    pub fn bypass_package(
        &self,
        id: i32,
        key: Selection,
        plan: crate::license::Plan,
    ) -> Result<crate::operations::bypass::Package> {
        if id <= 0 || key.generation != self.generation()? {
            return Err(CatalogError::Cancelled);
        }
        let mut index = self.browse.borrow_mut();
        if index
            .as_ref()
            .is_none_or(|v| v.generation != key.generation)
        {
            *index = Some(Index::build(self, key.generation)?);
        }
        let entry = index
            .as_ref()
            .and_then(|i| i.entries.get(key.index))
            .filter(|e| e.visible && !e.data.is_steam_type() && e.data.app_id == id)
            .ok_or(CatalogError::Cancelled)?;
        if plan != crate::license::Plan::Premium
            && (entry.data.is_premium || self.lookup(&[id])?.iter().any(|g| g.premium))
        {
            return Err(CatalogError::PremiumRequired);
        }
        entry.package.clone().ok_or(CatalogError::InvalidSchema)
    }
    pub fn sharing_source(
        &self,
        id: i32,
        key: Selection,
        plan: crate::license::Plan,
    ) -> Result<crate::sharing::Source> {
        if plan != crate::license::Plan::Premium {
            return Err(CatalogError::PremiumRequired);
        }
        let generation = self.generation()?;
        if generation != key.generation {
            return Err(CatalogError::Cancelled);
        }
        let mut cached = self.browse.borrow_mut();
        if cached.as_ref().is_none_or(|v| v.generation != generation) {
            *cached = Some(Index::build(self, generation)?);
        }
        cached
            .as_ref()
            .and_then(|v| v.entries.get(key.index))
            .filter(|e| e.visible && e.data.app_id == id && e.data.is_steam_type())
            .and_then(|e| e.sharing.clone())
            .ok_or(CatalogError::Cancelled)
    }
    pub fn browse_for(
        &self,
        request: &Request,
        root: &Path,
        plan: crate::license::Plan,
    ) -> Result<Value> {
        match request {
            Request::Library { search, page } => {
                return Library::scan(root)?.list(self, search, *page);
            }
            Request::Rich { .. } => return Err(CatalogError::InvalidSchema),
            _ => (),
        }
        let generation = self.generation()?;
        let mut cached = self.browse.borrow_mut();
        if cached.as_ref().is_none_or(|c| c.generation != generation) {
            *cached = Some(Index::build(self, generation)?);
        }
        let index = cached.as_ref().ok_or(CatalogError::Query)?;
        match request {
            Request::RecentArt {} => {
                let mut art = serde_json::Map::new();
                for &id in &index.recent {
                    let overlay = self.overrides(id)?;
                    let hero = overlay
                        .as_ref()
                        .and_then(|v| media::art(&v["catalog"]["library_hero_2x"]))
                        .or_else(|| media::cached_hero(root, id));
                    if let Some(url) = hero {
                        art.insert(id.to_string(), Value::String(url));
                    }
                }
                Ok(Value::Object(art))
            }
            Request::Home { offset, limit } => {
                index.home(self, *offset as usize, (*limit).clamp(1, 120) as usize)
            }
            Request::Bypass { .. } => index.bypass(self, request),
            Request::Detail { id, selection } if *id > 0 => index.detail(
                self,
                root,
                *id,
                *selection,
                plan == crate::license::Plan::Premium,
            ),
            _ => Err(CatalogError::InvalidSchema),
        }
    }
}
