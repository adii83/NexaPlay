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

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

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
}
