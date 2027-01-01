//! One writer per migration profile. No URL comes from a WebView command.
use crate::{
    cache::AssetCache,
    catalog::{CatalogError, CatalogStore, lock_writer},
    catalog_update::{CatalogManifest, CatalogPatch},
};
use nexaplay_profile::MigrationProfile;
use reqwest::{
    Client,
    header::{ETAG, IF_NONE_MATCH},
    redirect::Policy,
};
use std::{
    fs::File,
    path::Path,
    sync::{Arc, Mutex},
    time::Duration,
};
pub use tokio_util::sync::CancellationToken;
use url::Url;

pub(crate) type Result<T> = std::result::Result<T, CatalogError>;
pub(crate) struct Response {
    pub status: u16,
    pub etag: Option<String>,
    pub bytes: Vec<u8>,
}

pub(crate) async fn download(
    client: &Client,
    url: &Url,
    etag: Option<&str>,
    max: usize,
    seconds: u64,
) -> Result<Response> {
    // Allow loopback HTTP for offline fixtures. Refuse redirects and userinfo.
    if !(url.scheme() == "https"
        || url.scheme() == "http" && matches!(url.host_str(), Some("127.0.0.1" | "[::1]")))
        || url.password().is_some()
        || !url.username().is_empty()
    {
        return Err(CatalogError::Download);
    }
    download_request(client.get(url.clone()), etag, max, seconds).await
}

pub(crate) async fn download_request(
    request: reqwest::RequestBuilder,
    etag: Option<&str>,
    max: usize,
    seconds: u64,
) -> Result<Response> {
    let mut request = request.timeout(Duration::from_secs(seconds));
    if let Some(tag) = etag {
        request = request.header(IF_NONE_MATCH, tag);
    }
    let mut response = request.send().await.map_err(|_| CatalogError::Download)?;
    let status = response.status().as_u16();
    let etag = response
        .headers()
        .get(ETAG)
        .and_then(|v| v.to_str().ok())
        .filter(|v| !v.trim().is_empty())
        .map(str::to_owned);
    let mut bytes = Vec::new();
    if status == 200 {
        if response.content_length().is_some_and(|n| n > max as u64) {
            return Err(CatalogError::Download);
        }
        while let Some(chunk) = response.chunk().await.map_err(|_| CatalogError::Download)? {
            if chunk.len() > max - bytes.len() {
                return Err(CatalogError::Download);
            }
            bytes.extend_from_slice(&chunk);
        }
    }
    Ok(Response {
        status,
        etag,
        bytes,
    })
}

#[derive(serde::Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Sources {
    pub manifest: Option<Url>,
    pub details: Option<Url>,
    pub feeds: crate::feeds::Endpoints,
}

pub struct CatalogRuntime {
    db: Arc<Mutex<CatalogStore>>,
    pub(crate) client: Client,
    pub(crate) refresh: tokio::sync::Mutex<Option<Vec<String>>>,
    pub assets: AssetCache,
}

impl CatalogRuntime {
    /// Call from the existing blocking SQLite worker, never during shell startup.
    pub fn open(profile: &MigrationProfile, seed: &Path) -> Result<Self> {
        profile.initialize().map_err(|_| CatalogError::Io)?;
        let path = profile.root().join("data/catalog.sqlite");
        let writer: Arc<File> = lock_writer(&path)?;
        let store = CatalogStore::open_locked(&path, seed, writer.clone())?;
        let client = Client::builder()
            .user_agent("NexaPlay/1.0")
            .redirect(Policy::none())
            .build()
            .map_err(|_| CatalogError::Download)?;
        let assets = AssetCache::open(&profile.root().join("cache"), client.clone(), writer)?;
        Ok(Self {
            db: Arc::new(Mutex::new(store)),
            client,
            assets,
            refresh: Default::default(),
        })
    }

    pub fn read<T>(&self, f: impl FnOnce(&CatalogStore) -> Result<T>) -> Result<T> {
        let db = self.db.lock().map_err(|_| CatalogError::Io)?;
        f(&db)
    }

    pub(crate) async fn database<T: Send + 'static>(
        &self,
        f: impl FnOnce(&CatalogStore) -> Result<T> + Send + 'static,
    ) -> Result<T> {
        let db = self.db.clone();
        tokio::task::spawn_blocking(move || {
            let guard = db.lock().map_err(|_| CatalogError::Io)?;
            f(&guard)
        })
        .await
        .map_err(|_| CatalogError::Io)?
    }

    /// A partial chain can have committed before a download fails. Always
    /// compare persisted generations before telling Games to invalidate.
    pub async fn refresh_sources(
        &self,
        sources: &Sources,
        auth: Option<(&str, &str)>,
        cancel: &CancellationToken,
    ) -> Result<bool> {
        let initial = self.database(CatalogStore::generation).await?;
        let patch = match &sources.manifest {
            Some(url) => self.update(url, cancel).await.map(|_| ()),
            None => Ok(()),
        };
        if cancel.is_cancelled() {
            return Err(CatalogError::Cancelled);
        }
        let refresh = self
            .refresh_with_auth(&sources.feeds, false, cancel, auth)
            .await;
        let current = self.database(CatalogStore::generation).await?;
        if current != initial {
            return Ok(true);
        }
        patch?;
        let report = refresh?;
        if report.failed.is_empty() {
            Ok(false)
        } else {
            Err(CatalogError::Download)
        }
    }

    pub async fn reload_games(
        &self,
        sources: &Sources,
        auth: Option<(&str, &str)>,
        cancel: &CancellationToken,
    ) -> Result<()> {
        if let Some(url) = &sources.manifest {
            self.update(url, cancel).await?;
        }
        let report = self
            .refresh_with_auth(&sources.feeds, true, cancel, auth)
            .await?;
        if !report.failed.is_empty() {
            return Err(CatalogError::Download);
        }
        Ok(())
    }

    /// Fetch outside the DB lock. Restart at the last committed version.
    pub async fn update(&self, manifest_url: &Url, cancel: &CancellationToken) -> Result<i32> {
        let _gate = tokio::select! {
            _=cancel.cancelled()=>return Err(CatalogError::Cancelled),
            guard=self.refresh.lock()=>guard,
        };
        let local = self.database(CatalogStore::version).await?;
        let response = tokio::select! {
            _=cancel.cancelled()=>return Err(CatalogError::Cancelled),
            result=download(&self.client,manifest_url,None,4<<20,60)=>result?,
        };
        if response.status != 200 {
            return Err(CatalogError::Download);
        }
        let manifest = CatalogManifest::parse(&response.bytes)?;
        let mut current = local;
        for entry in manifest.chain(local)? {
            let url = entry.resolve_url(manifest_url)?;
            let max = usize::try_from(entry.size)
                .map_err(|_| CatalogError::InvalidSchema)?
                .min(256 << 20);
            let response = tokio::select! {
                _=cancel.cancelled()=>return Err(CatalogError::Cancelled),
                result=download(&self.client,&url,None,max,60)=>result?,
            };
            if response.status != 200 {
                return Err(CatalogError::Download);
            }
            let expected = entry.clone();
            let patch = tokio::task::spawn_blocking(move || {
                expected.verify(&response.bytes)?;
                let patch = CatalogPatch::parse(&response.bytes)?;
                if patch.to_version != expected.version {
                    return Err(CatalogError::InvalidSchema);
                }
                Ok(patch)
            })
            .await
            .map_err(|_| CatalogError::Io)??;
            let token = cancel.clone();
            self.database(move |db| db.apply_checked(&patch, &token))
                .await?;
            current = entry.version;
        }
        Ok(current)
    }
}
