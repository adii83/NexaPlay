//! HTTP contract tests exercise the real client without external endpoints.
use super::{
    tests::{fixture, query},
    *,
};
use crate::{
    catalog_update::hex_digest,
    feeds::{Endpoints, FeedKind},
    sources::CatalogRuntime,
};
use nexaplay_profile::MigrationProfile;
use serde_json::json;
use std::{
    io::{Read, Write},
    net::TcpListener,
    sync::{
        Arc, Mutex,
        atomic::{AtomicBool, AtomicUsize, Ordering},
    },
    time::Duration,
};
use tokio_util::sync::CancellationToken;
use url::Url;

type Reply = (u16, Vec<u8>);
#[derive(Default)]
struct Server {
    routes: Mutex<HashMap<String, Reply>>,
    requests: Mutex<Vec<(String, bool)>>,
    delayed: AtomicBool,
    retry: AtomicBool,
    active: AtomicUsize,
    peak: AtomicUsize,
}
impl Server {
    fn serve() -> (Arc<Self>, Url, CancellationToken) {
        let listener = TcpListener::bind("127.0.0.1:0").unwrap();
        listener.set_nonblocking(true).unwrap();
        let url = Url::parse(&format!("http://{}/", listener.local_addr().unwrap())).unwrap();
        let state = Arc::new(Self::default());
        let stop = CancellationToken::new();
        let shutdown = stop.clone();
        let server = state.clone();
        std::thread::spawn(move || {
            while !shutdown.is_cancelled() {
                let Ok((mut stream, _)) = listener.accept() else {
                    std::thread::sleep(Duration::from_millis(2));
                    continue;
                };
                let data = server.clone();
                let stop = shutdown.clone();
                std::thread::spawn(move || {
                    stream.set_nonblocking(false).unwrap();
                    let mut buf = [0; 4096];
                    stream
                        .set_read_timeout(Some(Duration::from_secs(4)))
                        .unwrap();
                    let mut used = 0;
                    while used < buf.len() && !buf[..used].ends_with(b"\r\n\r\n") {
                        let Ok(n) = stream.read(&mut buf[used..]) else {
                            return;
                        };
                        if n == 0 {
                            return;
                        }
                        used += n;
                    }
                    let request = String::from_utf8_lossy(&buf[..used]);
                    let path = request.split_whitespace().nth(1).unwrap().to_owned();
                    let tag = request.to_lowercase().contains("if-none-match: \"v1\"");
                    let n = data.active.fetch_add(1, Ordering::SeqCst) + 1;
                    data.peak.fetch_max(n, Ordering::SeqCst);
                    data.requests.lock().unwrap().push((path.clone(), tag));
                    let (status, body) =
                        if path == "/popular" && data.retry.swap(false, Ordering::SeqCst) {
                            (304, vec![])
                        } else {
                            data.routes
                                .lock()
                                .unwrap()
                                .get(&path)
                                .cloned()
                                .unwrap_or((404, vec![]))
                        };
                    while data.delayed.load(Ordering::SeqCst) && !stop.is_cancelled() {
                        std::thread::sleep(Duration::from_millis(3));
                    }
                    data.active.fetch_sub(1, Ordering::SeqCst);
                    let _ = write!(
                        stream,
                        "HTTP/1.1 {status} Test\r\nETag: \"v1\"\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
                        body.len()
                    );
                    let _ = stream.write_all(&body);
                });
            }
        });
        (state, url, stop)
    }
    fn set(&self, path: &str, status: u16, body: impl AsRef<[u8]>) {
        self.routes
            .lock()
            .unwrap()
            .insert(path.into(), (status, body.as_ref().to_vec()));
    }
    fn count(&self) -> usize {
        self.requests.lock().unwrap().len()
    }
    async fn wait(&self, n: usize) {
        tokio::time::timeout(Duration::from_secs(6), async {
            while self.count() < n {
                tokio::time::sleep(Duration::from_millis(5)).await;
            }
        })
        .await
        .unwrap();
    }
}

struct Test {
    dir: tempfile::TempDir,
    profile: MigrationProfile,
    http: Arc<Server>,
    base: Url,
    stop: CancellationToken,
}
impl Drop for Test {
    fn drop(&mut self) {
        self.stop.cancel();
    }
}
impl Test {
    fn new() -> Self {
        let dir = tempfile::tempdir().unwrap();
        let profile = MigrationProfile::new(dir.path()).unwrap();
        fixture(&dir.path().join("seed.sqlite"));
        let (http, base, stop) = Server::serve();
        Self {
            dir,
            profile,
            http,
            base,
            stop,
        }
    }
    fn open(&self) -> CatalogRuntime {
        CatalogRuntime::open(&self.profile, &self.dir.path().join("seed.sqlite")).unwrap()
    }
    fn endpoints(&self) -> Endpoints {
        let url = |name| self.base.join(name).unwrap();
        Endpoints {
            popular: url("popular"),
            new_fix: url("new"),
            fix_games: url("fix"),
            steam_games: url("steam"),
            website_index: url("website"),
            overrides: Some(url("overrides")),
        }
    }
    fn setup(&self) {
        self.http
            .set("/popular", 200, r#"{"30":{},"10":{},"other":[30,20]}"#);
        self.http.set("/new", 200, r#"{"games":["10",30]}"#);
        self.http.set("/fix", 200, r#"[{"appid":"40"}]"#);
        self.http.set("/steam", 200, r#"[{"appid":20}]"#);
        self.http.set("/website", 200, "[]");
        self.http.set("/overrides",200,r#"{"10":{"catalog":{"title":"Caf\u00e9 Game","protection":false,"price_normalized":0,"genre":"Action, Racing","has_denuvo":true},"detail":{"website":"local"}}}"#);
    }
}

#[tokio::test]
async fn refresh_atomic_retry_generation_search_and_restart() {
    let t = Test::new();
    t.setup();
    let rt = t.open();
    let token = CancellationToken::new();
    t.http.retry.store(true, Ordering::SeqCst);
    let urls = t.endpoints();
    let report = rt.refresh(&urls, false, &token).await.unwrap();
    assert_eq!(report.changed.len(), 6, "{report:?}");
    assert_eq!(report.affected, [10, 30, 40]);
    assert_eq!(report.generation, 1);
    assert!(rt.refresh(&urls, false, &token).await.unwrap().suppressed);
    assert_eq!(t.http.count(), 7);
    assert!(t.http.requests.lock().unwrap().iter().all(|(_, tag)| !*tag));
    rt.read(|db| {
        assert_eq!(db.feed_ids(FeedKind::Popular)?, [30, 10, 20]);
        assert_eq!(db.feed_ids(FeedKind::NewFix)?, [10, 30]);
        assert!(db.feed_ids(FeedKind::WebsiteIndex)?.is_empty());
        let row = &db.lookup(&[10])?[0];
        assert!(!row.protection && row.has_denuvo && row.premium);
        assert_eq!(row.genre, ["Action", "Racing"]);
        assert_eq!(row.price_normalized, 0);
        assert_eq!(db.query(&query("cafe game"))?.items[0].app_id, 10);
        assert_eq!(db.query(&query("alpha"))?.total_count, 0);
        assert_eq!(
            db.effective_protection(&[30, 40])?,
            HashMap::from([(30, true), (40, true)])
        );
        Ok(())
    })
    .unwrap();
    rt.assets.clear().unwrap();
    drop(rt);
    let rt = t.open();
    for name in [
        "/new",
        "/popular",
        "/fix",
        "/steam",
        "/website",
        "/overrides",
    ] {
        t.http.set(name, 304, "");
    }
    let report = rt.refresh(&urls, false, &token).await.unwrap();
    assert_eq!(report.not_modified.len(), 6);
    assert_eq!(report.generation, 1);
    assert!(
        t.http.requests.lock().unwrap()[7..]
            .iter()
            .all(|(_, tag)| *tag)
    );
    t.http.set("/new", 200, "{bad");
    t.http.set("/fix", 200, "[10]");
    t.http.set("/website", 200, "[2147483648]");
    t.http.set("/overrides", 200, "{}");
    let report = rt.refresh(&urls, true, &token).await.unwrap();
    assert_eq!(report.failed.len(), 3);
    assert_eq!(report.affected, [10]);
    assert_eq!(report.generation, 2);
    rt.read(|db| {
        assert_eq!(db.feed_ids(FeedKind::NewFix)?, [10, 30]);
        assert_eq!(db.feed_ids(FeedKind::FixGames)?, [40]);
        assert!(db.query(&query("alpha"))?.items[0].protection);
        assert_eq!(db.query(&query("cafe game"))?.total_count, 0);
        Ok(())
    })
    .unwrap();
    t.http.set("/popular", 200, "[20]");
    t.http.set(
        "/overrides",
        200,
        r#"{"30":{"catalog":{"title":"changed"}}}"#,
    );
    rt.read(|db|{db.writer()?.execute_batch("CREATE TRIGGER reject_overlay BEFORE INSERT ON catalog_runtime_overrides BEGIN SELECT RAISE(ABORT,'interrupt'); END;").unwrap();Ok(())}).unwrap();
    assert!(rt.refresh(&urls, true, &token).await.is_err());
    assert_eq!(
        rt.read(|db| db.feed_ids(FeedKind::Popular)).unwrap(),
        [30, 10, 20]
    );
    assert_eq!(rt.read(CatalogStore::generation).unwrap(), 2);
}

#[tokio::test]
async fn writer_exclusion_cancelled_refresh_keeps_local_reads_available() {
    let t = Test::new();
    t.setup();
    let rt = t.open();
    assert!(matches!(
        CatalogRuntime::open(&t.profile, Path::new("missing")),
        Err(CatalogError::Busy)
    ));
    let token = CancellationToken::new();
    t.http.delayed.store(true, Ordering::SeqCst);
    let urls = t.endpoints();
    let (result, ()) = tokio::join!(rt.refresh(&urls, false, &token), async {
        t.http.wait(1).await;
        assert_eq!(
            rt.read(|db| db.query(&query("alpha"))).unwrap().total_count,
            1
        );
        token.cancel();
    });
    assert!(matches!(result, Err(CatalogError::Cancelled)));
    assert_eq!(rt.read(CatalogStore::generation).unwrap(), 0);
    assert!(rt.read(|db| db.feed(FeedKind::NewFix)).unwrap().is_none());
}

#[tokio::test]
async fn manifest_integrity_resume_and_preserve_overrides() {
    let t = Test::new();
    t.setup();
    let rt = t.open();
    let cancel = CancellationToken::new();
    rt.refresh(&t.endpoints(), false, &cancel).await.unwrap();
    let url = t.base.join("manifest").unwrap();
    let row = json!({"appid":10,"name":"Renamed","normalized_name":"renamed","genre":[],"price_normalized":90000,
        "tier":"standard","pc_requirements":{},"protection":false,"has_denuvo":false,"requires_third_party":true});
    let first =
        json!({"schema_version":2,"from_version":7,"to_version":8,"upsert":[row],"delete":[20]})
            .to_string();
    let second =
        json!({"schema_version":2,"from_version":8,"to_version":9,"delete":[40]}).to_string();
    let entry = |version: i32, body: &str| json!({"version":version,"file":format!("{version}.json"),"size":body.len(),"sha256":hex_digest(body.as_bytes())});
    let manifest = |minimum: i32| {
        json!({"schema_version":1,"latest_version":9,"minimum_supported_version":minimum,
        "patches":[entry(9,&second),entry(8,&first)]})
        .to_string()
    };
    t.http.set("/manifest", 200, manifest(8));
    assert_eq!(
        rt.update(&url, &cancel).await,
        Err(CatalogError::UnsupportedBaseline)
    );
    t.http.set("/manifest", 200, manifest(7));
    t.http.set("/8.json", 200, &first);
    t.http.set("/9.json", 200, second.replace("40", "30"));
    assert_eq!(rt.update(&url, &cancel).await, Err(CatalogError::Corrupt));
    drop(rt);
    let rt = t.open();
    assert_eq!(rt.read(CatalogStore::version).unwrap(), 8);
    t.http.set("/9.json", 200, &second);
    assert_eq!(rt.update(&url, &cancel).await.unwrap(), 9);
    rt.read(|db| {
        assert!(db.lookup(&[20, 40])?.is_empty());
        assert_eq!(db.generation()?, 3);
        let game = &db.query(&query("cafe game"))?.items[0];
        assert!(game.requires_third_party && game.has_denuvo && !game.premium);
        assert_eq!(db.query(&query("renamed"))?.total_count, 0);
        Ok(())
    })
    .unwrap();
    t.http.set("/overrides", 200, "{}");
    rt.refresh(&t.endpoints(), true, &cancel).await.unwrap();
    assert_eq!(
        rt.read(|db| db.query(&query("renamed"))).unwrap().items[0].app_id,
        10
    );
    assert_eq!(
        t.http
            .requests
            .lock()
            .unwrap()
            .iter()
            .filter(|(p, _)| p == "/8.json")
            .count(),
        1
    );
}

#[tokio::test]
async fn lazy_detail_ttl_dedup_stale_and_clear() {
    let t = Test::new();
    t.setup();
    let rt = t.open();
    let token = CancellationToken::new();
    rt.refresh(&t.endpoints(), false, &token).await.unwrap();
    assert_eq!(t.http.count(), 6);
    t.http.set(
        "/10.json",
        200,
        r#"{"store_data":{"website":"original","developers":["Dev"]}}"#,
    );
    let (a, b) = tokio::join!(rt.detail(10, &t.base), rt.detail(10, &t.base));
    let first = a.unwrap().unwrap();
    assert_eq!(first, b.unwrap().unwrap());
    assert_eq!(first["store_data"]["website"], "local");
    assert_eq!(first["store_data"]["developers"][0], "Dev");
    let file = t.profile.root().join("cache/details/10.json");
    assert!(fs::read_to_string(&file).unwrap().contains("original"));
    t.http.set("/10.json", 503, "");
    assert_eq!(rt.detail(10, &t.base).await.unwrap().unwrap(), first);
    assert_eq!(t.http.count(), 7);
    File::options()
        .write(true)
        .open(&file)
        .unwrap()
        .set_modified(std::time::SystemTime::now() - Duration::from_secs(8 * 86400))
        .unwrap();
    assert_eq!(rt.detail(10, &t.base).await.unwrap().unwrap(), first);
    assert_eq!(t.http.count(), 8);
    t.http.set("/10.json", 404, "");
    assert!(rt.detail(10, &t.base).await.unwrap().is_none());
    fs::write(&file, b"broken").unwrap();
    t.http.set("/10.json", 200, "{}");
    assert!(rt.detail(10, &t.base).await.unwrap().is_some());
    rt.assets.invalidate_detail(10).unwrap();
    assert!(!file.exists());
    t.http.delayed.store(true, Ordering::SeqCst);
    let n = t.http.count();
    let (result, ()) = tokio::join!(rt.detail(10, &t.base), async {
        t.http.wait(n + 1).await;
        rt.assets.clear().unwrap();
        t.http.delayed.store(false, Ordering::SeqCst);
    });
    assert_eq!(result, Err(CatalogError::Cancelled));
    tokio::time::sleep(Duration::from_millis(40)).await;
    assert!(!file.exists());
    assert_eq!(
        rt.read(|db| db.feed_ids(FeedKind::NewFix)).unwrap(),
        [10, 30]
    );
    assert_eq!(rt.read(CatalogStore::version).unwrap(), 7);
}

#[tokio::test]
async fn cover_size_parallel_limit_dedup_and_old_epoch() {
    let t = Test::new();
    let rt = t.open();
    let mut bytes = std::io::Cursor::new(Vec::new());
    image::DynamicImage::new_rgb8(200, 300)
        .write_to(&mut bytes, image::ImageFormat::Png)
        .unwrap();
    let url = t.base.join("img").unwrap();
    t.http.set("/img", 200, bytes.into_inner());
    t.http.delayed.store(true, Ordering::SeqCst);
    let mut set = tokio::task::JoinSet::new();
    for id in [1, 1, 2, 3, 4, 5, 6, 7, 8] {
        let cache = rt.assets.clone();
        let url = url.clone();
        set.spawn(async move { cache.cover(id, &url, 100).await });
    }
    t.http.wait(6).await;
    t.http.delayed.store(false, Ordering::SeqCst);
    while let Some(path) = set.join_next().await {
        assert_eq!(
            image::image_dimensions(path.unwrap().unwrap()).unwrap(),
            (100, 150)
        );
    }
    assert_eq!(t.http.peak.load(Ordering::SeqCst), 6);
    assert_eq!(t.http.count(), 8);
    let path = rt.assets.cover(1, &url, 100).await.unwrap();
    assert_eq!(t.http.count(), 8);
    t.http.delayed.store(true, Ordering::SeqCst);
    let (result, ()) = tokio::join!(rt.assets.cover(1, &url, 120), async {
        t.http.wait(9).await;
        rt.assets.clear().unwrap();
        t.http.delayed.store(false, Ordering::SeqCst);
    });
    assert_eq!(result, Err(CatalogError::Cancelled));
    assert!(!path.exists());
    t.http.set("/img", 200, "invalid");
    assert!(rt.assets.cover(1, &url, 120).await.is_err());
    assert_eq!(fs::read_dir(path.parent().unwrap()).unwrap().count(), 0);
}

#[test]
fn reject_nonpositive_versions_and_missing_columns() {
    for sql in [
        "UPDATE catalog_meta SET value='0'",
        "UPDATE catalog_meta SET value='-1'",
        "ALTER TABLE games DROP COLUMN pc_requirements",
    ] {
        let dir = tempfile::tempdir().unwrap();
        let seed = dir.path().join("seed.sqlite");
        fixture(&seed);
        Connection::open(&seed).unwrap().execute_batch(sql).unwrap();
        let path = dir.path().join("catalog.sqlite");
        assert_eq!(
            CatalogStore::open(&path, &seed).unwrap_err(),
            CatalogError::InvalidSchema
        );
        assert!(!path.exists());
    }
}
