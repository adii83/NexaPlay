use super::*;
use catalog::{Package, body, drive};
use scraper::{Html, Selector};
use tokio::io::{AsyncReadExt, AsyncWriteExt};
use url::Url;

const LIMIT: u64 = 2 << 30;

fn confirmation(bytes: &[u8], id: &str) -> Result<Url> {
    let doc = Html::parse_document(std::str::from_utf8(bytes).map_err(|_| Error::Source)?);
    let forms = Selector::parse("form[action]").unwrap();
    let inputs = Selector::parse("input[name][value]").unwrap();
    for form in doc.select(&forms) {
        if form
            .attr("method")
            .is_some_and(|v| !v.eq_ignore_ascii_case("get"))
        {
            continue;
        }
        let Ok(mut url) = Url::parse(form.attr("action").unwrap_or("")) else {
            continue;
        };
        if !drive(&url) {
            continue;
        }
        let mut fields = BTreeMap::new();
        for (key, value) in url.query_pairs().chain(form.select(&inputs).map(|i| {
            (
                i.attr("name").unwrap().into(),
                i.attr("value").unwrap().into(),
            )
        })) {
            if key == "id" && value != id {
                return Err(Error::Source);
            }
            if matches!(key.as_ref(), "id" | "export" | "confirm" | "uuid") {
                fields.insert(key.into_owned(), value.into_owned());
            }
        }
        if fields.get("id").is_some_and(|v| v == id)
            && fields.get("confirm").is_some_and(|v| !v.is_empty())
        {
            fields.insert("export".into(), "download".into());
            url.query_pairs_mut().clear().extend_pairs(fields);
            return Ok(url);
        }
    }
    Err(Error::Source)
}
async fn fetch(
    client: &reqwest::Client,
    pkg: &Package,
    output: &mut tokio::fs::File,
    limit: u64,
) -> Result<()> {
    let mut url = pkg.gdrive_url.clone().ok_or(Error::Invalid)?;
    let mut confirmed = false;
    for _ in 0..6 {
        let mut response = client.get(url.clone()).send().await.map_err(|e| {
            if e.is_timeout() {
                Error::Timeout
            } else {
                Error::Source
            }
        })?;
        if response.status().is_redirection() {
            let next = response
                .headers()
                .get("location")
                .and_then(|v| v.to_str().ok())
                .and_then(|v| url.join(v).ok())
                .ok_or(Error::Source)?;
            if pkg.gdrive_id.is_empty()
                || !drive(&next)
                || !next
                    .query_pairs()
                    .filter(|(k, _)| k == "id")
                    .map(|(_, v)| v)
                    .eq([pkg.gdrive_id.as_str()])
            {
                return Err(Error::Source);
            }
            url = next;
            continue;
        }
        if response.status() != reqwest::StatusCode::OK {
            return Err(Error::Source);
        }
        if response
            .headers()
            .get("content-type")
            .and_then(|v| v.to_str().ok())
            .is_some_and(|v| v.to_ascii_lowercase().contains("html"))
        {
            if confirmed || pkg.gdrive_id.is_empty() {
                return Err(Error::Source);
            }
            url = confirmation(&body(&mut response, 256 << 10).await?, &pkg.gdrive_id)?;
            confirmed = true;
            continue;
        }
        let total = response.content_length();
        if total.is_some_and(|n| n == 0 || n > limit) {
            return Err(Error::Source);
        }
        let mut count = 0;
        while let Some(chunk) = response.chunk().await.map_err(|e| {
            if e.is_timeout() {
                Error::Timeout
            } else {
                Error::Source
            }
        })? {
            count += chunk.len() as u64;
            if count > limit {
                return Err(Error::Invalid);
            }
            output.write_all(&chunk).await?;
        }
        if count == 0 || total.is_some_and(|n| n != count) {
            return Err(Error::Source);
        }
        return Ok(());
    }
    Err(Error::Source)
}
async fn bounded(
    download: impl Future<Output = Result<()>>,
    token: &CancellationToken,
    deadline: Duration,
) -> Result<()> {
    tokio::select! {
        biased;
        _=token.cancelled()=>Err(Error::Cancelled),
        result=tokio::time::timeout(deadline,download)=>result.map_err(|_|Error::Timeout)?,
    }
}
pub(super) async fn all(
    source: &catalog::Source,
    root: &Path,
    packages: &[Package],
    work: &Path,
    token: &CancellationToken,
    progress: &Progress,
) -> Result<Vec<PathBuf>> {
    let mut files = Vec::new();
    for (i, pkg) in packages.iter().enumerate() {
        let dest = path(work, &pkg.filename)?;
        let download = async {
            let mut out = tokio::fs::File::create_new(&dest).await?;
            match source {
                catalog::Source::Official(client) => fetch(client, pkg, &mut out, LIMIT).await?,
                catalog::Source::Fixture => {
                    let origin = path(root, &format!("plugin-fixture/online/{}", pkg.gdrive_id))?;
                    let file = tokio::fs::File::open(origin)
                        .await
                        .map_err(|_| Error::Source)?;
                    let size = tokio::io::copy(&mut file.take(LIMIT + 1), &mut out).await?;
                    if !(1..=LIMIT).contains(&size) {
                        return Err(Error::Invalid);
                    }
                }
            }
            out.flush().await?;
            Ok(())
        };
        bounded(download, token, Duration::from_secs(1200)).await?;
        files.push(dest);
        progress(((i + 1) * 65 / packages.len()) as u8);
    }
    Ok(files)
}
fn bypass_source(file: &nexaplay_core::catalog::FixFile) -> Result<Package> {
    let mut url = Url::parse(&file.drive_url).map_err(|_| Error::Invalid)?;
    if url.scheme() != "https"
        || !url.username().is_empty()
        || url.password().is_some()
        || url.port().is_some()
    {
        return Err(Error::Invalid);
    }
    let mut id = String::new();
    if matches!(
        url.host_str(),
        Some("drive.google.com" | "drive.usercontent.google.com")
    ) {
        let path_id = url
            .path()
            .strip_prefix("/file/d/")
            .and_then(|s| s.split('/').next());
        let mut ids = url
            .query_pairs()
            .filter(|(k, _)| k == "id")
            .map(|(_, v)| v.into_owned())
            .chain(path_id.map(str::to_owned));
        id = ids.next().ok_or(Error::Invalid)?;
        if ids.next().is_some()
            || id.is_empty()
            || id.len() > 200
            || !id
                .bytes()
                .all(|b| b.is_ascii_alphanumeric() || matches!(b, b'-' | b'_'))
            || (!file.drive_id.is_empty() && file.drive_id != id)
        {
            return Err(Error::Invalid);
        }
        drop(ids);
        url = Url::parse(&format!(
            "https://drive.usercontent.google.com/download?id={id}&export=download&confirm=t"
        ))
        .map_err(|_| Error::Invalid)?;
    }
    Ok(Package {
        filename: file.filename.clone(),
        gdrive_id: id,
        gdrive_url: Some(url),
    })
}

pub(in crate::operations) async fn bypass_part(
    client: &reqwest::Client,
    file: &nexaplay_core::catalog::FixFile,
    dest: &Path,
    token: &CancellationToken,
) -> Result<()> {
    let pkg = bypass_source(file)?;
    bounded(
        async {
            let mut out = tokio::fs::File::create_new(dest).await?;
            fetch(client, &pkg, &mut out, 4 << 30).await?;
            out.flush().await?;
            Ok(())
        },
        token,
        Duration::from_secs(1200),
    )
    .await
}
#[cfg(test)]
mod tests {
    use super::*;
    const ID: &str = "fixture-id-42";
    #[test]
    fn bypass_identity_is_bound_before_request() {
        let mut file = nexaplay_core::catalog::FixFile {
            part: 1,
            filename: "p.rar".into(),
            drive_url: format!("https://drive.google.com/file/d/{ID}/view"),
            drive_id: ID.into(),
        };
        let pkg = bypass_source(&file).unwrap();
        assert!(drive(&pkg.gdrive_url.unwrap()));
        for bad in [
            "https://drive.google.com/uc?id=other",
            "https://drive.google.com/uc?id=fixture-id-42&id=x",
            "http://example.org",
            "https://a@example.org",
        ] {
            file.drive_url = bad.into();
            assert!(bypass_source(&file).is_err());
        }
    }
    #[tokio::test]
    async fn deadline_and_user_cancel_are_distinct() {
        let token = CancellationToken::new();
        assert_eq!(
            bounded(std::future::pending(), &token, Duration::from_millis(5)).await,
            Err(Error::Timeout)
        );
        token.cancel();
        assert_eq!(
            bounded(std::future::pending(), &token, Duration::from_secs(1200)).await,
            Err(Error::Cancelled)
        );
    }
    #[test]
    fn public_confirmation_has_one_origin_and_identity() {
        let html = r#"<form action="https://drive.usercontent.google.com/download?export=download"><input name="id" value="fixture-id-42"><input name="confirm" value="a&amp;b"></form>"#;
        let url = confirmation(html.as_bytes(), ID).unwrap();
        assert!(url.query_pairs().any(|(k, v)| k == "confirm" && v == "a&b"));
        for bad in [
            html.replace(ID, "other"),
            html.replace("google.com", "example.org"),
            html.replace("<form", "<form method='POST'"),
            "login".into(),
            "quota exceeded".into(),
        ] {
            assert!(confirmation(bad.as_bytes(), ID).is_err());
        }
    }
    #[tokio::test]
    async fn refuse_denial_partial_large_and_truncated_responses() {
        let client = reqwest::Client::builder()
            .redirect(reqwest::redirect::Policy::none())
            .no_proxy()
            .build()
            .unwrap();
        let tmp = tempfile::tempdir().unwrap();
        for (i, response) in [
            "403 Forbidden\r\n\r\n",
            "200 OK\r\nContent-Type: text/html\r\n\r\nlogin",
            "200 OK\r\nContent-Length: 0\r\n\r\n",
            "200 OK\r\nContent-Length: 6\r\n\r\nab",
            "200 OK\r\nContent-Length: 2147483649\r\n\r\n",
            "206 Partial Content\r\n\r\npart",
            "200 OK\r\nContent-Length: 3\r\n\r\nzip",
        ]
        .iter()
        .enumerate()
        {
            let pkg = Package {
                filename: "a.zip".into(),
                gdrive_id: ID.into(),
                gdrive_url: Some(super::super::tests::server(response).parse().unwrap()),
            };
            let mut out = tokio::fs::File::create_new(tmp.path().join(i.to_string()))
                .await
                .unwrap();
            assert_eq!(fetch(&client, &pkg, &mut out, LIMIT).await.is_ok(), i == 6);
        }
        for (i, response) in [
            "200 OK\r\nContent-Length: 4294967297\r\n\r\n",
            "200 OK\r\nContent-Length: 3\r\n\r\nrar",
        ]
        .iter()
        .enumerate()
        {
            let pkg = Package {
                filename: "a.rar".into(),
                gdrive_id: String::new(),
                gdrive_url: Some(super::super::tests::server(response).parse().unwrap()),
            };
            let mut out = tokio::fs::File::create_new(tmp.path().join(format!("part-{i}")))
                .await
                .unwrap();
            assert_eq!(
                fetch(&client, &pkg, &mut out, 4 << 30).await.is_ok(),
                i == 1
            );
        }
    }
}
