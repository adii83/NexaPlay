use super::*;
use std::fs;
use std::io::{Read, Write};
use std::net::TcpListener;

#[test]
fn hardware_parity_and_cached_value() {
    let vector: Value =
        serde_json::from_str(include_str!("../../../../tools/p06/vector.json")).unwrap();
    assert_eq!(device_id(" CPU-06  ", "  ", "UUID-06\n"), vector["device"]);
    assert_ne!(device_id("cpu-06", "", "UUID-06"), vector["device"]);
    let dir = tempfile::tempdir().unwrap();
    fs::create_dir(dir.path().join("license")).unwrap();
    let store = store::Store::new(dir.path(), false);
    let first = store.device(|| device_id("", "", "")).unwrap();
    assert_eq!(store.device(|| panic!("cache missed")).unwrap(), first);
}

#[test]
fn maps_server_contract() {
    for (reason, status) in [
        ("DIBANNED", Status::Banned),
        ("not_found", Status::NotFound),
        ("License tidak ditemukan", Status::NotFound),
        ("wrong_device", Status::DeviceMismatch),
        ("device berbeda", Status::DeviceMismatch),
        ("reset", Status::Reset),
        ("other", Status::Invalid),
    ] {
        let value = json!({"status":"error","reason":reason});
        assert_eq!(response(value.to_string().as_bytes()), Err(status));
    }
    assert_eq!(
        response(br#"{"status":"success","plan":"PREMIUM"}"#),
        Ok(Plan::Premium)
    );
    assert_eq!(
        response(br#"{"status":"success","plan":"new"}"#),
        Ok(Plan::Standard)
    );
    assert_eq!(response(b"invalid"), Err(Status::NetworkError));
    assert_eq!(response(b"{}"), Err(Status::Invalid));
    assert_eq!(
        response(br#"{"status":"success","plan":23}"#),
        Err(Status::NetworkError)
    );
}

fn config(port: u16) -> Config {
    Config {
        url: Url::parse(&format!("http://127.0.0.1:{port}/")).unwrap(),
        anon_key: "local-test".into(),
        store_secret: "synthetic-only-06".into(),
    }
}
#[test]
fn origins_and_standard_key() {
    let mut c = config(3000);
    assert!(!c.valid(false));
    assert!(c.valid(true));
    c.url = Url::parse("https://fixture.supabase.co/").unwrap();
    assert!(c.valid(false));
    assert!(!c.valid(true));
    c.url = Url::parse("https://fixture.supabase.co.evil.invalid/").unwrap();
    assert!(!c.valid(false));
    assert!(standard_key("NXP-TEST-1234-TEST-ABCD"));
    for k in [
        "NXP-TEST-1234-TEST",
        "NXP-TEST-1234-TEST-####",
        "",
        "NXP-TEST-1234-TEST-ABCD-X",
    ] {
        assert!(!standard_key(k))
    }
}

fn profile() -> (tempfile::TempDir, MigrationProfile) {
    let dir = tempfile::tempdir().unwrap();
    let profile = MigrationProfile::new(dir.path()).unwrap();
    profile.initialize().unwrap();
    (dir, profile)
}

#[tokio::test]
async fn mismatched_copy_never_grants_access() {
    let (_dir, p) = profile();
    let service = License::new(&p, Some(config(1)), true);
    service
        .store
        .save(
            "synthetic-only-06",
            "NXP-TEST-TEST-TEST-TEST".into(),
            "other".into(),
            Plan::Premium,
        )
        .unwrap();
    assert_eq!(
        service.verify(None, &CancellationToken::new()).await,
        Err(Status::DeviceMismatch)
    );
    assert!(service.session().await.is_err());
    let token = CancellationToken::new();
    token.cancel();
    assert_eq!(service.verify(None, &token).await, Err(Status::Cancelled));
}

#[tokio::test]
async fn standard_launcher_revalidates_and_rejects_wrong_plan() {
    let (_dir, p) = profile();
    let file = p.config().join("test-key");
    let server = TcpListener::bind("127.0.0.1:0").unwrap();
    let mut service = License::new(&p, Some(config(server.local_addr().unwrap().port())), true);
    service.standard = true;
    service.key_path = Some(file.clone());
    service.store = store::Store::new(p.root(), true);
    let token = CancellationToken::new();
    fs::write(&file, "invalid").unwrap();
    assert_eq!(service.verify(None, &token).await, Err(Status::Invalid));
    fs::write(&file, " nxp-test-test-test-test\n").unwrap();
    let worker = std::thread::spawn(move || {
        for plan in ["premium", "standard", "standard"] {
            let (mut sock, _) = server.accept().unwrap();
            sock.set_read_timeout(Some(Duration::from_secs(3))).unwrap();
            let mut buf = [0; 4096];
            let mut payload = String::new();
            while !payload.ends_with('}') {
                let n = sock.read(&mut buf).unwrap();
                assert!(n > 0);
                payload.push_str(std::str::from_utf8(&buf[..n]).unwrap());
            }
            assert!(payload.starts_with("POST /rest/v1/rpc/activate_license "));
            assert!(payload.contains("NXP-TEST-TEST-TEST-TEST"));
            let body = json!({"status":"success","plan":plan}).to_string();
            write!(
                sock,
                "HTTP/1.1 200 OK\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{}",
                body.len(),
                body
            )
            .unwrap();
        }
    });
    assert_eq!(service.verify(None, &token).await, Err(Status::WrongPlan));
    assert!(service.session().await.is_err());
    assert_eq!(service.verify(None, &token).await, Ok(Plan::Standard));
    *service.session.write().await = None;
    assert_eq!(service.verify(None, &token).await, Ok(Plan::Standard));
    assert!(!p.root().join("license/license.dat").exists());
    worker.join().unwrap();
}
