use super::*;

pub(super) async fn bounded_json(mut reply: reqwest::Response) -> Result<Value> {
    let mut bytes = Vec::new();
    while let Some(chunk) = reply.chunk().await.map_err(|_| CatalogError::Download)? {
        if chunk.len() > 1024 * 1024 - bytes.len() {
            return Err(INVALID);
        }
        bytes.extend_from_slice(&chunk);
    }
    serde_json::from_slice(&bytes).map_err(|_| INVALID)
}

/// Reserve once before POST. A lost reply stays uncertain across restarts.
pub struct Delivery {
    request: String,
    fingerprint: String,
}
impl Delivery {
    pub fn new(website: bool, app: i32, pin: &Pin, r: &Report) -> Self {
        let payload = json!([website, app, pin, r.reason, r.note]);
        Self {
            request: r.request_id.clone(),
            fingerprint: crate::catalog_update::hex_digest(payload.to_string().as_bytes()),
        }
    }
    pub fn begin(&self, root: &Path) -> Result<bool> {
        let conn = db(root)?;
        let added = conn
            .execute(
                "INSERT OR IGNORE INTO deliveries VALUES(?1,?2,0)",
                params![self.request, self.fingerprint],
            )
            .map_err(|_| CatalogError::Io)?;
        if added == 1 {
            return Ok(true);
        }
        let delivered: bool = conn
            .query_row(
                "SELECT delivered FROM deliveries WHERE request=? AND fingerprint=?",
                params![self.request, self.fingerprint],
                |row| row.get(0),
            )
            .map_err(|_| INVALID)?;
        if delivered {
            Ok(false)
        } else {
            Err(CatalogError::Busy)
        }
    }
    pub fn finish(&self, root: &Path, delivered: bool) -> Result<()> {
        let query = if delivered {
            "UPDATE deliveries SET delivered=1 WHERE request=? AND fingerprint=?"
        } else {
            "DELETE FROM deliveries WHERE request=? AND fingerprint=? AND delivered=0"
        };
        db(root)?
            .execute(query, params![self.request, self.fingerprint])
            .map_err(|_| CatalogError::Io)?;
        Ok(())
    }
}

pub struct NativeReporter<'a> {
    url: url::Url,
    chat: &'a str,
}
impl<'a> NativeReporter<'a> {
    pub fn new(fixture: bool, index: &url::Url, token: &str, chat: &'a str) -> Result<Self> {
        let url = if fixture {
            if token != "fixture-only" || chat != "fixture-only" {
                return Err(INVALID);
            }
            Website::new(true, index, None)?
                .base
                .join("native-report")
                .map_err(|_| INVALID)?
        } else {
            if token.is_empty()
                || !token
                    .bytes()
                    .all(|v| v.is_ascii_alphanumeric() || matches!(v, b':' | b'-' | b'_'))
            {
                return Err(INVALID);
            }
            url::Url::parse(&format!("https://api.telegram.org/bot{token}/sendMessage"))
                .map_err(|_| INVALID)?
        };
        Ok(Self { url, chat })
    }
    pub async fn send(self, app: i32, pin: &Pin, r: &Report) -> Result<Value> {
        if !r.valid() {
            return Err(INVALID);
        }
        let text = format!(
            "Steam Sharing\nAppID {app}\nAkun {}\n{}\n{}",
            pin.account_id,
            r.reason,
            r.note.trim()
        );
        let client = reqwest::Client::builder()
            .redirect(reqwest::redirect::Policy::none())
            .timeout(Duration::from_secs(8))
            .build()
            .map_err(|_| CatalogError::Download)?;
        let response=client.post(self.url).header("Content-Type","application/json")
            .body(json!({"chat_id":self.chat,"text":text,"link_preview_options":{"is_disabled":true}}).to_string())
            .send().await.map_err(|_|CatalogError::Download)?;
        let status = response.status().as_u16();
        let body = bounded_json(response).await?;
        if status == 200 && body["ok"] == true {
            return Ok(json!({"status":"delivered"}));
        }
        Err(CatalogError::Download)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn uncertain_receipts_do_not_resend_and_release_only_after_known_rejection() {
        let root = tempfile::tempdir().unwrap();
        std::fs::create_dir(root.path().join("data")).unwrap();
        let receipt = Delivery {
            request: "one".into(),
            fingerprint: "original".into(),
        };
        let other = Delivery {
            request: "one".into(),
            fingerprint: "other".into(),
        };
        assert!(receipt.begin(root.path()).unwrap());
        assert!(receipt.begin(root.path()).is_err());
        receipt.finish(root.path(), false).unwrap();
        assert!(receipt.begin(root.path()).unwrap());
        receipt.finish(root.path(), true).unwrap();
        assert!(!receipt.begin(root.path()).unwrap());
        assert!(other.begin(root.path()).is_err());
    }
}
