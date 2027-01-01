use nexaplay_runtime::catalog::CatalogQuery;
use serde::{Deserialize, Serialize};
use tauri::{Url, ipc::InvokeBody};

pub const MAX_PAYLOAD_BYTES: usize = 1024;

#[derive(Debug, PartialEq, Eq, Serialize)]
pub struct CommandError {
    pub code: &'static str,
}

impl CommandError {
    pub fn new(code: &'static str) -> Self {
        Self { code }
    }
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct Envelope {
    request: StatusRequest,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct GamesEnvelope {
    request: CatalogQuery,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields, rename_all = "camelCase")]
struct StatusRequest {
    schema_version: u8,
}

pub fn trusted_document(url: &Url, development: bool) -> bool {
    if !url.username().is_empty()
        || url.password().is_some()
        || url.query().is_some()
        || !matches!(url.path(), "" | "/" | "/index.html")
    {
        return false;
    }
    let bundled = url.port().is_none()
        && (url.scheme() == "http" && url.host_str() == Some("tauri.localhost")
            || url.scheme() == "tauri" && url.host_str() == Some("localhost"));
    bundled
        || development
            && url.scheme() == "http"
            && url.host_str() == Some("127.0.0.1")
            && url.port() == Some(1420)
}

pub fn authorize(label: &str, url: &Url, development: bool) -> Result<(), CommandError> {
    if label != "main" || !trusted_document(url, development) {
        return Err(CommandError::new("caller_denied"));
    }
    Ok(())
}

#[cfg(any(not(feature = "boundary-probe"), test))]
pub fn validate_browse(
    body: &InvokeBody,
) -> Result<nexaplay_runtime::catalog::browse::Request, CommandError> {
    use nexaplay_runtime::catalog::browse::Request;
    #[derive(Deserialize)]
    #[serde(rename_all = "camelCase", deny_unknown_fields)]
    struct BrowseEnvelope {
        schema_version: u8,
        request: Request,
    }
    let invalid = || CommandError::new("invalid_payload");
    let InvokeBody::Json(value) = body else {
        return Err(invalid());
    };
    if value.to_string().len() > MAX_PAYLOAD_BYTES {
        return Err(invalid());
    }
    let envelope: BrowseEnvelope = serde_json::from_value(value.clone()).map_err(|_| invalid())?;
    if envelope.schema_version != 1
        || matches!(envelope.request,Request::Rich{id}|Request::Detail{id,..} if id<=0)
    {
        return Err(invalid());
    }
    Ok(envelope.request)
}

pub fn validate_status(body: &InvokeBody) -> Result<(), CommandError> {
    let InvokeBody::Json(value) = body else {
        return Err(CommandError::new("invalid_payload"));
    };
    // This bounds the command's parsed JSON envelope, not the transport's allocation.
    if value.to_string().len() > MAX_PAYLOAD_BYTES {
        return Err(CommandError::new("payload_too_large"));
    }
    let envelope: Envelope =
        serde_json::from_value(value.clone()).map_err(|_| CommandError::new("invalid_payload"))?;
    if envelope.request.schema_version != 1 {
        return Err(CommandError::new("unsupported_schema"));
    }
    Ok(())
}

pub fn validate_games(body: &InvokeBody) -> Result<CatalogQuery, CommandError> {
    let InvokeBody::Json(value) = body else {
        return Err(CommandError::new("invalid_payload"));
    };
    if value.to_string().len() > 4096 {
        return Err(CommandError::new("payload_too_large"));
    }
    let envelope: GamesEnvelope =
        serde_json::from_value(value.clone()).map_err(|_| CommandError::new("invalid_payload"))?;
    if envelope.request.schema_version != 1
        || envelope.request.search.chars().count() > 128
        || envelope.request.genres.len() > 48
        || envelope
            .request
            .genres
            .iter()
            .any(|g| g.is_empty() || g.len() > 96)
        || envelope.request.limit == 0
        || envelope.request.limit > 100
    {
        return Err(CommandError::new("invalid_payload"));
    }
    Ok(envelope.request)
}

#[cfg(any(not(feature = "boundary-probe"), test))]
pub fn validate_cover(body: &InvokeBody) -> Result<(i32, u32), CommandError> {
    #[derive(Deserialize)]
    #[serde(deny_unknown_fields)]
    struct CoverEnvelope {
        request: Cover,
    }
    #[derive(Deserialize)]
    #[serde(deny_unknown_fields, rename_all = "camelCase")]
    struct Cover {
        schema_version: u8,
        app_id: i32,
        width: u32,
    }
    let invalid = || CommandError::new("invalid_payload");
    let InvokeBody::Json(v) = body else {
        return Err(invalid());
    };
    if v.to_string().len() > MAX_PAYLOAD_BYTES {
        return Err(invalid());
    }
    let CoverEnvelope { request: r } = serde_json::from_value(v.clone()).map_err(|_| invalid())?;
    if r.schema_version != 1 || r.app_id <= 0 || !matches!(r.width, 200 | 300 | 400) {
        return Err(invalid());
    }
    Ok((r.app_id, r.width))
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn browse_rejects_external_paths_urls_and_invalid_ids() {
        for request in [
            serde_json::json!({"kind":"library","page":1,"search":"","root":"C:/"}),
            serde_json::json!({"kind":"rich","id":0}),
            serde_json::json!({"kind":"rich","id":10,"url":"http://example.com"}),
        ] {
            assert!(
                validate_browse(&InvokeBody::Json(
                    serde_json::json!({"schemaVersion":1,"request":request})
                ))
                .is_err()
            );
        }
    }
    #[test]
    fn caller_uses_native_identity_and_exact_origin() {
        for url in [
            "http://tauri.localhost/",
            "http://tauri.localhost/index.html#games",
            "tauri://localhost/index.html",
        ] {
            assert!(authorize("main", &Url::parse(url).unwrap(), false).is_ok());
            assert!(authorize("remote-panel", &Url::parse(url).unwrap(), false).is_err());
        }
        for url in [
            "https://example.invalid/",
            "http://127.0.0.1:17953/",
            "http://tauri.localhost.evil.invalid/",
            "http://tauri.localhost:99/",
            "http://user@tauri.localhost/",
            "http://tauri.localhost/other.html",
            "http://tauri.localhost/?origin=local",
            "data:text/html,test",
            "file:///C:/test.html",
            "https://tauri.localhost/",
        ] {
            assert!(
                authorize("main", &Url::parse(url).unwrap(), false).is_err(),
                "{url}"
            );
        }
        let dev = Url::parse("http://127.0.0.1:1420/#home").unwrap();
        assert!(authorize("main", &dev, true).is_ok());
        assert!(authorize("main", &dev, false).is_err());
    }

    #[test]
    fn strict_envelope_version_types_and_size() {
        assert!(validate_status(&InvokeBody::Json(json!({"request":{"schemaVersion":1}}))).is_ok());
        for value in [
            json!(null),
            json!([]),
            json!({}),
            json!({"request":null}),
            json!({"request":{"schemaVersion":"1"}}),
            json!({"request":{"schemaVersion":-1}}),
            json!({"request":{"schemaVersion":256}}),
            json!({"request":{"schemaVersion":1,"path":"C:/Steam"}}),
            json!({"request":{"schemaVersion":1},"origin":"local"}),
        ] {
            assert_eq!(
                validate_status(&InvokeBody::Json(value)),
                Err(CommandError::new("invalid_payload"))
            );
        }
        assert_eq!(
            validate_status(&InvokeBody::Json(json!({"request":{"schemaVersion":2}}))),
            Err(CommandError::new("unsupported_schema"))
        );
        assert_eq!(
            validate_status(&InvokeBody::Json(json!({"padding":"x".repeat(1025)}))),
            Err(CommandError::new("payload_too_large"))
        );
        assert_eq!(
            validate_status(&InvokeBody::Raw(vec![0; 4])),
            Err(CommandError::new("invalid_payload"))
        );
    }

    #[test]
    fn cover_accepts_only_id_and_bounded_size() {
        let mut body = json!({"request":{"schemaVersion":1,"appId":10,"width":300}});
        assert_eq!(
            validate_cover(&InvokeBody::Json(body.clone())),
            Ok((10, 300))
        );
        body["request"]["url"] = json!("https://example.invalid");
        assert!(validate_cover(&InvokeBody::Json(body)).is_err());
        assert!(
            validate_cover(&InvokeBody::Json(
                json!({"request":{"schemaVersion":1,"appId":10,"width":8000}})
            ))
            .is_err()
        );
    }

    #[test]
    fn games_payload_is_bounded_and_strict() {
        let valid = serde_json::json!({
            "request": {
                "schemaVersion": 1,
                "search": "cafe",
                "premium": null,
                "protection": null,
                "genres": ["Racing"],
                "applyDefaultPriceFloor": false,
                "offset": 0,
                "limit": 20,
                "orderSeed": 20261228
            }
        });
        assert!(validate_games(&InvokeBody::Json(valid)).is_ok());
        for value in [
            serde_json::json!({"request": {"schemaVersion": 2, "search": "", "offset": 0, "limit": 20, "orderSeed": 1}}),
            serde_json::json!({"request": {"schemaVersion": 1, "search": "", "offset": 0, "limit": 101, "orderSeed": 1}}),
            serde_json::json!({"request": {"schemaVersion": 1, "search": "", "offset": 0, "limit": 20, "orderSeed": 1, "path": "C:/"}}),
        ] {
            assert_eq!(
                validate_games(&InvokeBody::Json(value)),
                Err(CommandError::new("invalid_payload"))
            );
        }
    }
}
