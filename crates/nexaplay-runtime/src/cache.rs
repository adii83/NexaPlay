//! Disposable assets only. The catalog and source snapshots live in data/.
use crate::{
    catalog::CatalogError,
    catalog_overlay,
    catalog_update::hex_digest,
    sources::{CatalogRuntime, Result, download},
};
use image::{ImageFormat, ImageReader, Limits};
use reqwest::Client;
use serde_json::Value;
use std::{
    collections::HashMap,
    fs::{self, File},
    io::{Cursor, Write},
    path::{Path, PathBuf},
    sync::{Arc, Mutex},
    time::Duration,
};
use tokio::sync::{Semaphore, watch};
use url::Url;

const MIB: usize = 1 << 20;
const DETAIL_TTL: Duration = Duration::from_secs(7 * 86400);
const COVER_LIMIT: usize = 16 * MIB;
const DETAIL_LIMIT: usize = 8 * MIB;

#[derive(Debug, Clone, PartialEq, Eq, Hash)]
enum Key {
    Detail(i32),
    Cover(i32, String, u32),
}
impl Key {
    fn name(&self) -> String {
        match self {
            Self::Detail(id) => format!("{id}.json"),
            Self::Cover(id, hash, width) => format!("{id}_{hash}_{width}.png"),
        }
    }
    fn limit(&self) -> usize {
        match self {
            Self::Detail(_) => DETAIL_LIMIT,
            Self::Cover(..) => COVER_LIMIT,
        }
    }
    fn directory(&self) -> &'static str {
        match self {
            Self::Detail(_) => "details",
            Self::Cover(..) => "covers",
        }
    }
}

#[derive(Clone, Debug)]
enum Asset {
    Detail(Arc<Value>),
    Cover(PathBuf),
    Missing,
}
type Reply = Option<Result<Asset>>;
struct Flight {
    tx: watch::Sender<Reply>,
    epoch: u64,
}
#[derive(Default)]
struct State {
    epoch: u64,
    active: HashMap<Key, Arc<Flight>>,
    writes: u8,
}
struct Inner {
    _writer: Arc<File>,
    client: Client,
    root: PathBuf,
    state: Mutex<State>,
    slots: Semaphore,
}
#[derive(Clone)]
pub struct AssetCache(Arc<Inner>);

fn io<T>(_: T) -> CatalogError {
    CatalogError::Io
}

fn trim(dir: &Path, cap: u64, target: u64) -> Result<()> {
    let mut files = Vec::new();
    let mut total = 0;
    for entry in fs::read_dir(dir).map_err(io)? {
        let entry = entry.map_err(io)?;
        if !entry.file_type().map_err(io)?.is_file() {
            continue;
        }
        let meta = entry.metadata().map_err(io)?;
        files.push((meta.modified().map_err(io)?, entry.path(), meta.len()));
        total += meta.len();
    }
    if total > cap || cap == 0 {
        files.sort_unstable();
        for (_, path, size) in files {
            if cap != 0 && total <= target {
                break;
            }
            fs::remove_file(path).map_err(io)?;
            total -= size;
        }
    }
    Ok(())
}

fn maintain(root: &Path) -> Result<()> {
    trim(&root.join("covers"), 250 << 20, 200 << 20)?;
    trim(&root.join("details"), 100 << 20, 90 << 20)
}

fn parse_detail(bytes: &[u8]) -> Result<Asset> {
    let value: Value = serde_json::from_slice(bytes).map_err(|_| CatalogError::InvalidSchema)?;
    if !value.is_object() {
        return Err(CatalogError::InvalidSchema);
    }
    Ok(Asset::Detail(Arc::new(value)))
}

fn poster(bytes: &[u8], width: u32) -> Result<Vec<u8>> {
    let mut reader = ImageReader::new(Cursor::new(bytes))
        .with_guessed_format()
        .map_err(io)?;
    let mut limits = Limits::default();
    limits.max_image_width = Some(8192);
    limits.max_image_height = Some(8192);
    limits.max_alloc = Some(64 << 20);
    reader.limits(limits);
    let image = reader.decode().map_err(|_| CatalogError::Corrupt)?;
    let mut out = Cursor::new(Vec::new());
    image
        .thumbnail(
            width.min(image.width()),
            (width * 3 / 2).min(image.height()),
        )
        .write_to(&mut out, ImageFormat::Png)
        .map_err(io)?;
    Ok(out.into_inner())
}

impl AssetCache {
    pub(crate) fn open(root: &Path, client: Client, writer: Arc<File>) -> Result<Self> {
        for name in ["covers", "details"] {
            let dir = root.join(name);
            fs::create_dir_all(&dir).map_err(io)?;
            if fs::symlink_metadata(&dir)
                .map_err(io)?
                .file_type()
                .is_symlink()
            {
                return Err(CatalogError::Io);
            }
            #[cfg(windows)]
            if std::os::windows::fs::MetadataExt::file_attributes(
                &fs::symlink_metadata(&dir).map_err(io)?,
            ) & 0x400
                != 0
            {
                return Err(CatalogError::Io);
            }
        }
        maintain(root)?;
        Ok(Self(Arc::new(Inner {
            _writer: writer,
            client,
            root: root.into(),
            state: Default::default(),
            slots: Semaphore::new(6),
        })))
    }
    fn path(&self, key: &Key) -> PathBuf {
        self.0.root.join(key.directory()).join(key.name())
    }

    // Both invalidation and the final rename hold the same lock. Comparing the
    // flight identity also protects a new request for the same key after reset.
    pub fn clear(&self) -> Result<()> {
        let mut state = self.0.state.lock().map_err(io)?;
        state.epoch = state.epoch.checked_add(1).ok_or(CatalogError::Io)?;
        for (_, job) in state.active.drain() {
            job.tx.send_replace(Some(Err(CatalogError::Cancelled)));
        }
        for dir in ["details", "covers"] {
            trim(&self.0.root.join(dir), 0, 0)?;
        }
        Ok(())
    }
    pub fn invalidate_detail(&self, id: i32) -> Result<()> {
        let mut state = self.0.state.lock().map_err(io)?;
        let key = Key::Detail(id);
        if let Some(job) = state.active.remove(&key) {
            job.tx.send_replace(Some(Err(CatalogError::Cancelled)));
        }
        match fs::remove_file(self.path(&key)) {
            Ok(()) => Ok(()),
            Err(e) if e.kind() == std::io::ErrorKind::NotFound => Ok(()),
            Err(_) => Err(CatalogError::Io),
        }
    }
    pub async fn cover(&self, id: i32, url: &Url, width: u32) -> Result<PathBuf> {
        if id <= 0 || !(1..=1024).contains(&width) {
            return Err(CatalogError::InvalidSchema);
        }
        let key = Key::Cover(id, hex_digest(url.as_str().as_bytes()), width);
        match self.get(key, url.clone()).await? {
            Asset::Cover(path) => Ok(path),
            _ => Err(CatalogError::Download),
        }
    }
    async fn get(&self, key: Key, url: Url) -> Result<Asset> {
        let mut rx = {
            let mut state = self.0.state.lock().map_err(io)?;
            if let Some(job) = state.active.get(&key) {
                job.tx.subscribe()
            } else {
                let (tx, rx) = watch::channel(None);
                let flight = Arc::new(Flight {
                    tx,
                    epoch: state.epoch,
                });
                state.active.insert(key.clone(), flight.clone());
                let cache = self.clone();
                // Dropping a single waiter cannot cancel another caller's download.
                tokio::spawn(async move {
                    let result = cache.resolve(&key, &url, &flight).await;
                    let mut state = cache.0.state.lock().unwrap_or_else(|e| e.into_inner());
                    if state
                        .active
                        .get(&key)
                        .is_some_and(|job| Arc::ptr_eq(job, &flight))
                    {
                        state.active.remove(&key);
                        flight.tx.send_replace(Some(result));
                    }
                });
                rx
            }
        };
        rx.wait_for(Option::is_some)
            .await
            .map_err(io)?
            .clone()
            .ok_or(CatalogError::Io)?
    }
    async fn resolve(&self, key: &Key, url: &Url, flight: &Arc<Flight>) -> Result<Asset> {
        let _slot = self.0.slots.acquire().await.map_err(io)?;
        if flight.tx.borrow().is_some() {
            return Err(CatalogError::Cancelled);
        }
        let path = self.path(key);
        let lookup = key.clone();
        let cached = tokio::task::spawn_blocking(move || {
            let meta = fs::symlink_metadata(&path).ok()?;
            if !meta.is_file() || meta.len() == 0 || meta.len() > lookup.limit() as u64 {
                return None;
            }
            let bytes = fs::read(&path).ok()?;
            match lookup {
                Key::Detail(_) => Some((
                    parse_detail(&bytes).ok()?,
                    meta.modified().ok()?.elapsed().unwrap_or_default() < DETAIL_TTL,
                )),
                Key::Cover(_, _, width) => {
                    let reader = ImageReader::with_format(Cursor::new(&bytes), ImageFormat::Png);
                    let (w, h) = reader.into_dimensions().ok()?;
                    if w > width || h > width * 3 / 2 {
                        return None;
                    }
                    image::load_from_memory_with_format(&bytes, ImageFormat::Png).ok()?;
                    Some((Asset::Cover(path), true))
                }
            }
        })
        .await
        .map_err(io)?;
        if let Some((asset, true)) = cached {
            return Ok(asset);
        }
        let seconds = if matches!(key, Key::Detail(_)) {
            30
        } else {
            60
        };
        let mut stopped = flight.tx.subscribe();
        let response = tokio::select! {
            _=stopped.wait_for(Option::is_some)=>return Err(CatalogError::Cancelled),
            result=download(&self.0.client,url,None,key.limit(),seconds)=>result,
        };
        let bytes = match response {
            Ok(r) if r.status == 200 => r.bytes,
            Ok(r) if r.status == 404 => return Ok(Asset::Missing),
            _ => return cached.map(|(v, _)| v).ok_or(CatalogError::Download),
        };
        let (cache, key, job) = (self.clone(), key.clone(), flight.clone());
        tokio::task::spawn_blocking(move || {
            let path = cache.path(&key);
            let (asset, data) = match key {
                Key::Detail(_) => match parse_detail(&bytes) {
                    Ok(asset) => (asset, bytes),
                    Err(err) => return cached.map(|(v, _)| v).ok_or(err),
                },
                Key::Cover(_, _, width) => (Asset::Cover(path.clone()), poster(&bytes, width)?),
            };
            let mut state = cache.0.state.lock().map_err(io)?;
            if job.epoch != state.epoch
                || !state.active.get(&key).is_some_and(|f| Arc::ptr_eq(f, &job))
            {
                return Err(CatalogError::Cancelled);
            }
            let mut file = tempfile::NamedTempFile::new_in(path.parent().ok_or(CatalogError::Io)?)
                .map_err(io)?;
            file.write_all(&data).map_err(io)?;
            file.as_file().sync_all().map_err(io)?;
            file.persist(path).map_err(io)?;
            state.writes += 1;
            if state.writes >= 20 {
                state.writes = 0;
                maintain(&cache.0.root)?;
            }
            Ok(asset)
        })
        .await
        .map_err(io)?
    }
}

impl CatalogRuntime {
    pub async fn detail(&self, id: i32, base: &Url) -> Result<Option<Value>> {
        if id <= 0 {
            return Err(CatalogError::InvalidSchema);
        }
        let mut url = base.clone();
        url.path_segments_mut()
            .map_err(|_| CatalogError::InvalidSchema)?
            .pop_if_empty()
            .push(&format!("{id}.json"));
        let Asset::Detail(data) = self.assets.get(Key::Detail(id), url).await? else {
            return Ok(None);
        };
        let overlay = self.database(move |db| db.overrides(id)).await?;
        let raw = Arc::unwrap_or_clone(data);
        Ok(Some(match overlay.and_then(|v| v.get("detail").cloned()) {
            Some(ov) => catalog_overlay::detail(raw, &ov),
            None => raw,
        }))
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn trim_removes_oldest_down_to_target_only_above_cap() {
        let dir = tempfile::tempdir().unwrap();
        for n in 1..=4 {
            let path = dir.path().join(n.to_string());
            fs::write(&path, [0; 10]).unwrap();
            File::options()
                .write(true)
                .open(path)
                .unwrap()
                .set_modified(std::time::UNIX_EPOCH + Duration::from_secs(n))
                .unwrap();
        }
        trim(dir.path(), 40, 10).unwrap();
        assert_eq!(fs::read_dir(dir.path()).unwrap().count(), 4);
        trim(dir.path(), 30, 10).unwrap();
        assert_eq!(fs::read_dir(dir.path()).unwrap().count(), 1);
        assert!(dir.path().join("4").exists());
    }
}
