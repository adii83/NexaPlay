use crate::{
    catalog::{CatalogError, CatalogStore},
    catalog_overlay,
    sources::{CatalogRuntime, Result, download},
};
use rusqlite::{Connection, OptionalExtension, params};
use serde_json::Value;
use std::collections::HashSet;
use tokio_util::sync::CancellationToken;
use url::Url;

#[derive(Clone, Copy, Debug, Hash, Eq, PartialEq)]
pub enum FeedKind {
    Popular,
    NewFix,
    FixGames,
    SteamGames,
    WebsiteIndex,
    Overrides,
}
pub const ALL_FEEDS: [FeedKind; 5] = [
    FeedKind::Popular,
    FeedKind::NewFix,
    FeedKind::FixGames,
    FeedKind::SteamGames,
    FeedKind::WebsiteIndex,
];

impl FeedKind {
    fn key(self) -> &'static str {
        match self {
            Self::Popular => "appid_populer",
            Self::NewFix => "new_fix_games",
            Self::FixGames => "fix_games",
            Self::SteamGames => "steam_games",
            Self::WebsiteIndex => "website_index",
            Self::Overrides => "nexaplay_override",
        }
    }
}

#[derive(serde::Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Endpoints {
    pub popular: Url,
    pub new_fix: Url,
    pub fix_games: Url,
    pub steam_games: Url,
    pub website_index: Url,
    pub overrides: Option<Url>,
}

#[derive(Debug, Default)]
pub struct Refresh {
    pub changed: Vec<FeedKind>,
    pub not_modified: Vec<FeedKind>,
    pub failed: Vec<FeedKind>,
    pub affected: Vec<i32>,
    pub generation: u64,
    pub suppressed: bool,
}

fn positive(value: &Value) -> Option<i32> {
    value
        .as_i64()
        .and_then(|n| i32::try_from(n).ok())
        .or_else(|| value.as_str()?.trim().parse().ok())
        .filter(|n| *n > 0)
}

pub(crate) fn ordered_ids(root: &Value) -> Vec<i32> {
    fn visit(node: &Value, add: &mut impl FnMut(i32)) {
        match node {
            Value::Object(map) => {
                for (key, value) in map {
                    if let Ok(id) = key.parse::<i32>()
                        && id > 0
                    {
                        add(id);
                    }
                    if key == "appid"
                        && let Some(id) = positive(value)
                    {
                        add(id);
                    }
                    visit(value, add);
                }
            }
            Value::Array(items) => {
                for item in items {
                    if let Some(id) = positive(item) {
                        add(id);
                    } else {
                        visit(item, add);
                    }
                }
            }
            _ => (),
        }
    }
    let mut seen = HashSet::new();
    let mut ids = Vec::new();
    visit(root, &mut |id| {
        if seen.insert(id) {
            ids.push(id)
        }
    });
    ids
}

fn parse(kind: FeedKind, body: &str) -> Result<Value> {
    let root: Value = serde_json::from_str(body).map_err(|_| CatalogError::InvalidSchema)?;
    let valid = match kind {
        FeedKind::WebsiteIndex => return crate::sharing::cards(root),
        FeedKind::Overrides => catalog_overlay::validate(&root),
        FeedKind::Popular => positive(&root).is_some() || !ordered_ids(&root).is_empty(),
        _ => root
            .get("games")
            .unwrap_or(&root)
            .as_array()
            .is_some_and(|rows| {
                rows.iter().any(|row| {
                    kind == FeedKind::NewFix && positive(row).is_some()
                        || row.get("appid").and_then(positive).is_some()
                })
            }),
    };
    let mut root = valid.then_some(root).ok_or(CatalogError::InvalidSchema)?;
    if kind == FeedKind::SteamGames {
        let rows = if root.is_array() {
            &mut root
        } else {
            &mut root["games"]
        };
        for row in rows.as_array_mut().ok_or(CatalogError::InvalidSchema)? {
            if let Some(obj) = row.as_object_mut() {
                obj.retain(|k, _| {
                    matches!(
                        k.as_str(),
                        "appid"
                            | "title"
                            | "category"
                            | "publisher"
                            | "poster"
                            | "protection"
                            | "premium"
                            | "target_appid"
                            | "username"
                            | "dapatkan_kode"
                    )
                });
            }
        }
        if root.is_object() {
            return Ok(root["games"].take());
        }
    }
    Ok(root)
}

pub(crate) fn source(db: &Connection, kind: FeedKind) -> Result<Option<Value>> {
    let text: Option<String> = db
        .query_row(
            "SELECT body FROM migration_sources WHERE kind=?",
            [kind.key()],
            |r| r.get(0),
        )
        .optional()
        .map_err(|_| CatalogError::Query)?;
    text.map(|body| parse(kind, &body)).transpose()
}

impl CatalogStore {
    pub fn feed(&self, kind: FeedKind) -> Result<Option<Value>> {
        source(&self.connection, kind)
    }
    pub fn feed_ids(&self, kind: FeedKind) -> Result<Vec<i32>> {
        Ok(self
            .feed(kind)?
            .map(|v| positive(&v).map_or_else(|| ordered_ids(&v), |id| vec![id]))
            .unwrap_or_default())
    }
    pub fn overrides(&self, id: i32) -> Result<Option<Value>> {
        self.connection.query_row("SELECT json_extract(body,?1) FROM migration_sources WHERE kind='nexaplay_override'",
            [format!("$.\"{id}\"")],|r|r.get::<_,Option<String>>(0)).optional().map_err(|_|CatalogError::Query)?
            .flatten().map(|text|serde_json::from_str(&text).map_err(|_|CatalogError::InvalidSchema)).transpose()
    }
}

struct Request {
    kind: FeedKind,
    url: Url,
    origin: String,
    cached: Option<(Option<String>, String)>,
}
enum Change {
    Keep,
    Replace {
        body: String,
        etag: Option<String>,
        changed: bool,
    },
}

const OFFICIAL_INDEX: &str = "https://sharing.nexaplayid.store/api/app/v1/steam-sharing";

fn project(kind: FeedKind, body: String) -> Result<String> {
    let parsed = parse(kind, &body)?;
    Ok(
        if matches!(kind, FeedKind::WebsiteIndex | FeedKind::SteamGames) {
            parsed.to_string()
        } else {
            body
        },
    )
}

impl Request {
    fn official_index(&self) -> bool {
        self.kind == FeedKind::WebsiteIndex && self.url.as_str() == OFFICIAL_INDEX
    }
    async fn get(
        &self,
        client: &reqwest::Client,
        tag: Option<&str>,
        auth: Option<&(String, String)>,
    ) -> Result<crate::sources::Response> {
        if self.official_index()
            && let Some((user, pass)) = auth
        {
            let request = client.get(self.url.clone()).basic_auth(user, Some(pass));
            return crate::sources::download_request(request, tag, 8 << 20, 8).await;
        }
        download(client, &self.url, tag, 32 << 20, 60).await
    }
    fn load(db: &CatalogStore, kind: FeedKind, url: Url) -> Result<Self> {
        let origin = crate::catalog_update::hex_digest(url.as_str().as_bytes());
        let cached = db
            .connection
            .query_row(
                "SELECT etag,body FROM migration_sources WHERE kind=? AND origin=?",
                params![kind.key(), origin],
                |r| Ok((r.get::<_, Option<String>>(0)?, r.get::<_, String>(1)?)),
            )
            .optional()
            .map_err(|_| CatalogError::Query)?
            .filter(|(_, body)| {
                parse(kind, body).is_ok_and(|v| {
                    !matches!(kind, FeedKind::WebsiteIndex | FeedKind::SteamGames)
                        || serde_json::to_string(&v).is_ok_and(|serialized| serialized == *body)
                })
            });
        Ok(Self {
            kind,
            url,
            origin,
            cached,
        })
    }
    async fn fetch(
        &self,
        client: &reqwest::Client,
        auth: Option<(String, String)>,
    ) -> Result<Change> {
        let tag = self.cached.as_ref().and_then(|(tag, _)| tag.as_deref());
        let mut reply = self.get(client, tag, auth.as_ref()).await?;
        if reply.status == 304 {
            if self.cached.is_some() {
                return Ok(Change::Keep);
            }
            reply = self.get(client, None, auth.as_ref()).await?;
        }
        if reply.status != 200 {
            return Err(CatalogError::Download);
        }
        let body = String::from_utf8(reply.bytes).map_err(|_| CatalogError::InvalidSchema)?;
        let kind = self.kind;
        let body = tokio::task::spawn_blocking(move || project(kind, body))
            .await
            .map_err(|_| CatalogError::Io)??;
        let changed = self
            .cached
            .as_ref()
            .is_none_or(|(_, previous)| previous != &body);
        Ok(Change::Replace {
            body,
            etag: reply.etag,
            changed,
        })
    }
}

impl CatalogRuntime {
    pub async fn refresh(
        &self,
        endpoints: &Endpoints,
        force: bool,
        cancel: &CancellationToken,
    ) -> Result<Refresh> {
        self.refresh_with_auth(endpoints, force, cancel, None).await
    }
    pub(crate) async fn refresh_with_auth(
        &self,
        endpoints: &Endpoints,
        force: bool,
        cancel: &CancellationToken,
        auth: Option<(&str, &str)>,
    ) -> Result<Refresh> {
        let mut gate = tokio::select! {
            _=cancel.cancelled()=>return Err(CatalogError::Cancelled),
            guard=self.refresh.lock()=>guard,
        };
        let urls = [
            &endpoints.popular,
            &endpoints.new_fix,
            &endpoints.fix_games,
            &endpoints.steam_games,
            &endpoints.website_index,
        ];
        let pairs: Vec<_> = ALL_FEEDS
            .into_iter()
            .zip(urls.into_iter().cloned())
            .chain(
                endpoints
                    .overrides
                    .clone()
                    .map(|url| (FeedKind::Overrides, url)),
            )
            .collect();
        let requests = self
            .database(move |db| {
                pairs
                    .into_iter()
                    .map(|(kind, url)| Request::load(db, kind, url))
                    .collect::<Result<Vec<_>>>()
            })
            .await?;
        let origins = requests
            .iter()
            .map(|r| r.origin.clone())
            .collect::<Vec<_>>();
        if !force && gate.as_ref() == Some(&origins) && requests.iter().all(|r| r.cached.is_some())
        {
            return Ok(Refresh {
                suppressed: true,
                generation: self.database(CatalogStore::generation).await?,
                ..Default::default()
            });
        }
        *gate = None;
        let mut tasks = tokio::task::JoinSet::new();
        for request in requests {
            let client = self.client.clone();
            let credentials = auth
                .filter(|_| request.official_index())
                .map(|(u, p)| (u.to_owned(), p.to_owned()));
            tasks.spawn(async move {
                let result = request.fetch(&client, credentials).await;
                (request.kind, request.origin, result)
            });
        }
        let mut changes = Vec::new();
        while let Some(result) = tokio::select! {
            _=cancel.cancelled()=>return Err(CatalogError::Cancelled),
            item=tasks.join_next()=>item,
        } {
            changes.push(result.map_err(|_| CatalogError::Io)?);
        }
        let token = cancel.clone();
        let report = self
            .database(move |db| publish(db, changes, &token))
            .await?;
        if report.failed.is_empty() {
            *gate = Some(origins);
        }
        Ok(report)
    }
}

fn publish(
    db: &CatalogStore,
    changes: Vec<(FeedKind, String, Result<Change>)>,
    cancel: &CancellationToken,
) -> Result<Refresh> {
    let mut writer = db.writer()?;
    let tx = writer.transaction().map_err(|_| CatalogError::Io)?;
    let mut report = Refresh::default();
    for (kind, origin, result) in changes {
        match result {
            Ok(Change::Keep) => report.not_modified.push(kind),
            Err(_) => report.failed.push(kind),
            Ok(Change::Replace {
                body,
                etag,
                changed,
            }) => {
                tx.execute(
                    "INSERT OR REPLACE INTO migration_sources(kind,origin,etag,body) VALUES(?,?,?,?)",
                    params![kind.key(),origin,etag,body],
                ).map_err(|_| CatalogError::Io)?;
                if changed {
                    report.changed.push(kind);
                }
            }
        }
    }
    if report.changed.iter().any(|k| {
        matches!(
            k,
            FeedKind::FixGames | FeedKind::NewFix | FeedKind::Overrides
        )
    }) {
        report.affected = catalog_overlay::reconcile(&tx, cancel)?;
    }
    if !report.changed.is_empty() {
        tx.execute(
            "UPDATE migration_state SET generation=generation+1 WHERE id=1",
            [],
        )
        .map_err(|_| CatalogError::Io)?;
    }
    if cancel.is_cancelled() {
        return Err(CatalogError::Cancelled);
    }
    tx.commit().map_err(|_| CatalogError::Io)?;
    report.generation = db.generation()?;
    Ok(report)
}

#[cfg(test)]
mod sharing_tests {
    use super::*;
    #[test]
    fn index_auth_requires_exact_route_and_feed() {
        let mut request = Request {
            kind: FeedKind::WebsiteIndex,
            url: OFFICIAL_INDEX.parse().unwrap(),
            origin: String::new(),
            cached: None,
        };
        assert!(request.official_index());
        request.kind = FeedKind::SteamGames;
        assert!(!request.official_index());
        request.kind = FeedKind::WebsiteIndex;
        for url in [
            format!("{OFFICIAL_INDEX}?next=bad"),
            OFFICIAL_INDEX.replace("https:", "http:"),
            OFFICIAL_INDEX.replace(".store/", ".store.example/"),
            format!("{OFFICIAL_INDEX}/20"),
        ] {
            request.url = url.parse().unwrap();
            assert!(!request.official_index());
        }
    }
}
