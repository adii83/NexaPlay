use super::*;
use reqwest::header::{self, HeaderMap};
use std::time::{SystemTime, UNIX_EPOCH};
use tokio::sync::Mutex;
use url::Url;

const SOURCE: &str = "https://api.github.com/repos/adii83/Nexaplay-Metadata-Override/contents/online_fix.json?ref=main";
const LIMIT: u64 = 4 << 20;
#[derive(Deserialize, Clone)]
pub(super) struct Package {
    pub filename: String,
    pub gdrive_id: String,
    #[serde(default, deserialize_with = "deserialize_url")]
    pub gdrive_url: Option<Url>,
}
fn deserialize_url<'de, D: serde::Deserializer<'de>>(
    d: D,
) -> std::result::Result<Option<Url>, D::Error> {
    Option::<String>::deserialize(d)?
        .filter(|s| !s.trim().is_empty())
        .map(|s| Url::parse(&s).map_err(serde::de::Error::custom))
        .transpose()
}
#[derive(Deserialize, Clone)]
pub(super) struct Entry {
    pub appid: i32,
    pub files: Vec<Package>,
    pub password: Option<String>,
}

pub(super) fn drive(url: &Url) -> bool {
    url.scheme() == "https"
        && url.port().is_none()
        && url.username().is_empty()
        && url.password().is_none()
        && matches!(
            (url.host_str(), url.path()),
            (Some("drive.google.com"), "/uc" | "/download")
                | (Some("drive.usercontent.google.com"), "/download")
        )
}
fn parse(bytes: &[u8]) -> Result<BTreeMap<u32, Entry>> {
    if bytes.len() as u64 > LIMIT {
        return Err(Error::Invalid);
    }
    let rows: Vec<Entry> = serde_json::from_slice(bytes).map_err(|_| Error::Invalid)?;
    let mut entries = BTreeMap::new();
    for mut row in rows {
        if row.appid <= 0
            || row.files.len() > 64
            || row
                .password
                .as_ref()
                .is_some_and(|p| p.contains('\0') || p.encode_utf16().count() > 1024)
        {
            return Err(Error::Invalid);
        }
        let mut names = BTreeSet::new();
        for pkg in &mut row.files {
            let id = &pkg.gdrive_id;
            if !valid_name(&pkg.filename)
                || pkg.filename.encode_utf16().count() > 180
                || !names.insert(pkg.filename.to_uppercase())
                || !(10..=200).contains(&id.len())
                || !id
                    .bytes()
                    .all(|b| b.is_ascii_alphanumeric() || matches!(b, b'-' | b'_'))
            {
                return Err(Error::Invalid);
            }
            let url = pkg.gdrive_url.get_or_insert_with(|| {
                Url::parse(&format!(
                    "https://drive.google.com/uc?export=download&id={id}"
                ))
                .unwrap()
            });
            if !drive(url)
                || !url
                    .query_pairs()
                    .filter(|(k, _)| k == "id")
                    .map(|(_, v)| v)
                    .eq([id.as_str()])
            {
                return Err(Error::Invalid);
            }
        }
        if entries.insert(row.appid as u32, row).is_some() {
            return Err(Error::Invalid);
        }
    }
    Ok(entries)
}
#[derive(Serialize, Deserialize)]
struct Snapshot {
    #[serde(rename = "Json")]
    json: String,
    #[serde(rename = "ETag")]
    etag: Option<String>,
    #[serde(rename = "Source")]
    source: String,
}
#[derive(Default)]
struct Cache {
    entries: BTreeMap<u32, Entry>,
    etag: Option<String>,
    loaded: bool,
    retry: u64,
    error: Option<Error>,
}
fn seconds(t: SystemTime) -> u64 {
    t.duration_since(UNIX_EPOCH).unwrap_or_default().as_secs()
}
fn backoff(headers: &HeaderMap, now: u64) -> u64 {
    let retry = headers
        .get(header::RETRY_AFTER)
        .and_then(|v| v.to_str().ok())
        .and_then(|v| {
            v.parse()
                .ok()
                .map(|s| now.saturating_add(s))
                .or_else(|| httpdate::parse_http_date(v).ok().map(seconds))
        })
        .unwrap_or(0);
    let reset = headers
        .get("x-ratelimit-reset")
        .and_then(|v| v.to_str().ok())
        .and_then(|v| v.parse().ok())
        .filter(|s| *s < 253402300799)
        .unwrap_or(0);
    retry.max(reset).clamp(now + 60, now + 86400)
}
pub struct Catalog {
    state: Mutex<Cache>,
    pub(super) source: Source,
}
pub(super) enum Source {
    Fixture,
    Official(reqwest::Client),
}
impl Catalog {
    pub fn fixture() -> Self {
        Self {
            state: Default::default(),
            source: Source::Fixture,
        }
    }
    pub fn official() -> Result<Self> {
        let client = reqwest::Client::builder()
            .user_agent("NexaPlay/1.0")
            .redirect(reqwest::redirect::Policy::none())
            .read_timeout(Duration::from_secs(60))
            .build()
            .map_err(|_| Error::Source)?;
        Ok(Self {
            state: Default::default(),
            source: Source::Official(client),
        })
    }
    pub async fn refresh(
        &self,
        profile: &MigrationProfile,
        token: &CancellationToken,
    ) -> Result<()> {
        self.get(profile, 0, token).await.map(|_| ())
    }
    pub(super) async fn get(
        &self,
        profile: &MigrationProfile,
        id: u32,
        token: &CancellationToken,
    ) -> Result<Option<Entry>> {
        tokio::select! {
            biased;
            _=token.cancelled()=>Err(Error::Cancelled),
            result=self.lookup(profile,id)=>result,
        }
    }
    async fn lookup(&self, profile: &MigrationProfile, id: u32) -> Result<Option<Entry>> {
        let mut cache = self.state.lock().await;
        let root = profile.root();
        let now = seconds(SystemTime::now());
        if now >= cache.retry {
            let file = path(root, "cache/online_fix_catalog.json")?;
            if !cache.loaded {
                if matches!(self.source, Source::Official(_))
                    && let Ok(bytes) = bounded_file(&file, LIMIT * 8).await
                    && let Ok(snap) = serde_json::from_slice::<Snapshot>(&bytes)
                    && snap.source == SOURCE
                    && let Ok(entries) = parse(snap.json.as_bytes())
                {
                    cache.entries = entries;
                    cache.etag = snap.etag.filter(|e| {
                        !e.trim().is_empty() && header::HeaderValue::from_str(e).is_ok()
                    });
                }
                cache.loaded = true;
            }
            let result = match &self.source {
                Source::Fixture => {
                    let file = path(root, "plugin-fixture/online/online_fix.json")?;
                    bounded_file(&file, LIMIT)
                        .await
                        .and_then(|b| parse(&b))
                        .map(|rows| cache.entries = rows)
                }
                Source::Official(client) => {
                    let nonce = SystemTime::now()
                        .duration_since(UNIX_EPOCH)
                        .unwrap_or_default()
                        .as_nanos();
                    let mut request = client
                        .get(format!("{SOURCE}&nexaplay_check={nonce}"))
                        .timeout(Duration::from_secs(15))
                        .header(header::ACCEPT, "application/vnd.github.raw+json")
                        .header("X-GitHub-Api-Version", "2022-11-28")
                        .header(header::CACHE_CONTROL, "no-cache, max-age=0");
                    if let Some(etag) = &cache.etag {
                        request = request.header(header::IF_NONE_MATCH, etag);
                    }
                    update(&mut cache, &file, request).await
                }
            };
            cache.finish(result, seconds(SystemTime::now()));
        }
        if let Some(error) = cache.error {
            return Err(error);
        }
        Ok(cache.entries.get(&id).cloned())
    }
}
impl Cache {
    fn finish(&mut self, result: Result<()>, now: u64) {
        self.error = result.err();
        self.retry = self.retry.max(now + if result.is_ok() { 600 } else { 60 });
    }
}
async fn update(cache: &mut Cache, file: &Path, request: reqwest::RequestBuilder) -> Result<()> {
    let mut response = request.send().await.map_err(|_| Error::Source)?;
    match response.status().as_u16() {
        304 if cache.etag.is_some() => return Ok(()),
        403 | 429 => {
            cache.retry = backoff(response.headers(), seconds(SystemTime::now()));
            return Err(Error::RateLimited);
        }
        200 => (),
        _ => return Err(Error::Source),
    }
    let etag = response
        .headers()
        .get(header::ETAG)
        .and_then(|v| v.to_str().ok())
        .filter(|s| !s.trim().is_empty())
        .map(str::to_owned);
    let bytes = body(&mut response, LIMIT).await?;
    let entries = parse(&bytes)?;
    let snap = Snapshot {
        json: String::from_utf8(bytes).map_err(|_| Error::Invalid)?,
        etag: etag.clone(),
        source: SOURCE.into(),
    };
    let target = file.to_owned();
    // A read-only cache must not invalidate a verified network response.
    let _ = tokio::task::spawn_blocking(move || journal::save(&target, &snap, LIMIT * 8)).await;
    cache.etag = etag;
    cache.entries = entries;
    Ok(())
}
pub(super) async fn body(response: &mut reqwest::Response, max: u64) -> Result<Vec<u8>> {
    if response.content_length().is_some_and(|n| n > max) {
        return Err(Error::Invalid);
    }
    let mut bytes = Vec::new();
    while let Some(chunk) = response.chunk().await.map_err(|_| Error::Source)? {
        if (bytes.len() + chunk.len()) as u64 > max {
            return Err(Error::Invalid);
        }
        bytes.extend_from_slice(&chunk);
    }
    Ok(bytes)
}
async fn bounded_file(file: &Path, max: u64) -> Result<Vec<u8>> {
    use tokio::io::AsyncReadExt;
    let mut data = Vec::new();
    tokio::fs::File::open(file)
        .await
        .map_err(|_| Error::Source)?
        .take(max + 1)
        .read_to_end(&mut data)
        .await?;
    if data.len() as u64 > max {
        return Err(Error::Invalid);
    }
    Ok(data)
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;
    #[test]
    fn reject_entire_invalid_update_and_preserve_password() {
        let pkg = json!({"filename":"part.zip","gdrive_id":"fixture-12345","gdrive_url":" "});
        let good = json!({"appid":42,"files":[pkg],"password":" x "});
        let rows = parse(json!([good]).to_string().as_bytes()).unwrap();
        assert_eq!(rows[&42].password.as_deref(), Some(" x "));
        assert_eq!(
            rows[&42].files[0].gdrive_url.as_ref().unwrap().host_str(),
            Some("drive.google.com")
        );
        for invalid in [
            good.clone(),
            json!({"appid":-1,"files":[]}),
            json!({"appid":1,"files":[],"password":123}),
            json!({"appid":1,"files":[],"password":"😀".repeat(513)}),
            json!({"appid":1,"files":[pkg,pkg]}),
            json!({"appid":1,"files":[{"filename":"../x","gdrive_id":"fixture-12345"}]}),
            json!({"appid":1,"files":[{"filename":"x","gdrive_id":"fixture-12345","gdrive_url":"https://drive.google.com/uc?id=fixture-54321"}]}),
        ] {
            assert!(parse(json!([good, invalid]).to_string().as_bytes()).is_err());
        }
        assert!(parse(b"[]").unwrap().is_empty());
    }
    #[tokio::test]
    async fn conditional_cache_rejects_stale_and_honors_backoff() {
        let tmp = tempfile::tempdir().unwrap();
        let profile = MigrationProfile::new(tmp.path()).unwrap();
        profile.initialize().unwrap();
        let file = profile.root().join("cache/online_fix_catalog.json");
        let catalog = Catalog::official().unwrap();
        let Source::Official(client) = &catalog.source else {
            unreachable!()
        };
        let mut state = catalog.state.lock().await;
        let good = r#"[{"appid":42,"files":[]}]"#;
        let server = super::super::tests::server(&format!(
            "200 OK\r\nETag: \"ok\"\r\nContent-Length: {}\r\n\r\n{good}",
            good.len()
        ));
        update(&mut state, &file, client.get(server)).await.unwrap();
        assert_eq!(state.etag.as_deref(), Some("\"ok\""));
        let original = fs::read(&file).unwrap();
        let server = super::super::tests::server("200 OK\r\nContent-Length: 2\r\n\r\n{}");
        let result = update(&mut state, &file, client.get(server)).await;
        assert!(result.is_err());
        let now = seconds(SystemTime::now());
        state.finish(result, now);
        assert_eq!(state.retry, now + 60);
        drop(state);
        assert!(
            catalog
                .get(&profile, 42, &CancellationToken::new())
                .await
                .is_err()
        );
        let mut state = catalog.state.lock().await;
        let server = super::super::tests::server("304 Not Modified\r\n\r\n");
        update(&mut state, &file, client.get(server)).await.unwrap();
        state.finish(Ok(()), now);
        assert_eq!(state.retry, now + 600);
        assert!(state.entries.contains_key(&42));
        assert_eq!(fs::read(&file).unwrap(), original);
        let server =
            super::super::tests::server("429 Too Many Requests\r\nRetry-After: 900\r\n\r\n");
        assert_eq!(
            update(&mut state, &file, client.get(server)).await,
            Err(Error::RateLimited)
        );
        assert!(state.retry >= now + 900);
        let mut headers = HeaderMap::new();
        headers.insert("x-ratelimit-reset", "200000".parse().unwrap());
        assert_eq!(backoff(&headers, 1000), 87400);
        headers.insert(
            "retry-after",
            "Thu, 01 Jan 1970 00:20:00 GMT".parse().unwrap(),
        );
        headers.remove("x-ratelimit-reset");
        assert_eq!(backoff(&headers, 1000), 1200);
    }
}
