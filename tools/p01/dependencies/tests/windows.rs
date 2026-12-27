#![cfg(windows)]
use aes::cipher::{BlockDecryptMut, BlockEncryptMut, KeyIvInit, block_padding::Pkcs7};
use base64::{Engine, engine::general_purpose::STANDARD};
use sha2::{Digest, Sha256};
use std::{
    collections::HashMap,
    io::{Read, Write},
    net::{TcpListener, TcpStream},
    process::{Command, Stdio},
    thread,
    time::Duration,
};

fn vector(kind: &str) -> serde_json::Value {
    let out = Command::new("pwsh.exe")
        .args([
            "-NoProfile",
            "-NonInteractive",
            "-File",
            "tests/fixture.ps1",
            kind,
        ])
        .output()
        .unwrap();
    assert!(out.status.success(), "fixture generation failed");
    serde_json::from_slice(&out.stdout).unwrap()
}

#[test]
fn dotnet_store_bytes_and_synthetic_device() {
    let v = vector("store");
    let bytes = STANDARD.decode(v["encoded"].as_str().unwrap()).unwrap();
    let key = Sha256::digest(v["input"].as_str().unwrap().as_bytes());
    let (iv, cipher) = bytes.split_at(16);
    let decrypt = || cbc::Decryptor::<aes::Aes256>::new(&key, iv.into());
    let plain = decrypt().decrypt_padded_vec_mut::<Pkcs7>(cipher).unwrap();
    assert_eq!(
        std::str::from_utf8(&plain).unwrap(),
        r#"{"fixture":"NexaPlay ✓","version":1}"#
    );
    let encrypted =
        cbc::Encryptor::<aes::Aes256>::new(&key, iv.into()).encrypt_padded_vec_mut::<Pkcs7>(&plain);
    assert_eq!(encrypted, cipher);
    assert!(
        decrypt()
            .decrypt_padded_vec_mut::<Pkcs7>(&cipher[..cipher.len() - 1])
            .is_err()
    );
    let values = [" cpu-test ", "  ", "id-test"];
    let raw = values
        .iter()
        .zip(["missing_cpu", "missing_mb", "missing_uuid"])
        .map(|(s, fallback)| match s.trim() {
            "" => fallback,
            v => v,
        })
        .collect::<Vec<_>>()
        .join("|");
    assert_eq!(format!("{:x}", Sha256::digest(raw)), v["device"]);
    let root = tempfile::tempdir().unwrap();
    let target = root.path().join("store.fixture");
    std::fs::write(&target, b"previous").unwrap();
    let mut staged = tempfile::NamedTempFile::new_in(root.path()).unwrap();
    staged
        .write_all(v["encoded"].as_str().unwrap().as_bytes())
        .unwrap();
    staged.persist(&target).unwrap();
    assert_eq!(std::fs::read_to_string(target).unwrap(), v["encoded"]);
}

#[test]
fn com_wmi_read_only_on_worker() {
    thread::spawn(|| {
        let con = wmi::WMIConnection::new().unwrap();
        type Row = HashMap<String, wmi::Variant>;
        let rows: Vec<Row> = con
            .raw_query("SELECT BuildNumber FROM Win32_OperatingSystem")
            .unwrap();
        assert_eq!(rows.len(), 1);
        assert!(rows[0].contains_key("BuildNumber"));
        assert!(
            con.raw_query::<Row>("SELECT * FROM NexaPlay_FixtureMissing")
                .is_err()
        );
    })
    .join()
    .unwrap();
}

#[test]
fn inherited_ipc_checks_child_pid_and_bounded_request() {
    for request in [b"1:PING".as_slice(), b"2:PING", &[b'x'; 66]] {
        let mut child = Command::new(env!("CARGO_BIN_EXE_p01-dependencies"))
            .stdin(Stdio::piped())
            .stdout(Stdio::piped())
            .spawn()
            .unwrap();
        let pid = child.id();
        child.stdin.take().unwrap().write_all(request).unwrap();
        let output = child.wait_with_output().unwrap();
        if request == b"1:PING" {
            assert!(output.status.success());
            assert_eq!(
                String::from_utf8(output.stdout).unwrap().trim(),
                format!("1:PONG:{pid}")
            );
        } else {
            assert_eq!(output.status.code(), Some(2));
            assert!(output.stdout.is_empty());
        }
    }
}

#[test]
fn sqlite_temp_catalog_transaction_and_fts5() {
    let mut db = rusqlite::Connection::open_in_memory().unwrap();
    db.execute_batch("CREATE VIRTUAL TABLE games USING fts5(title);")
        .unwrap();
    db.execute(
        "INSERT INTO games(rowid,title) VALUES(?1,?2)",
        (42, "Uji Katalog"),
    )
    .unwrap();
    let tx = db.transaction().unwrap();
    tx.execute("DELETE FROM games", []).unwrap();
    tx.rollback().unwrap();
    assert_eq!(
        db.query_row(
            "SELECT rowid FROM games WHERE games MATCH ?1",
            ["katalog"],
            |r| r.get::<_, i64>(0)
        )
        .unwrap(),
        42
    );
}

#[test]
fn imap_search_fetch_multipart_fixture() {
    use imap_proto::{AttributeValue, MailboxDatum, Response, Status};
    let literal = concat!(
        "From: Demo <noreply@example.invalid>\r\nDate: Sun, 27 Dec 2026 08:00:00 +0000\r\n",
        "Subject: =?utf-8?Q?Bukti_=E2=9C=93?=\r\nMIME-Version: 1.0\r\n",
        "Content-Type: multipart/alternative; boundary=demo\r\n\r\n",
        "--demo\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n",
        "VGVzdCBvbmx5\r\n--demo\r\nContent-Type: text/html\r\n\r\n<p>Test only</p>\r\n--demo--\r\n"
    );
    let wire = format!(
        "A1 OK fixture login\r\n* SEARCH 1 2\r\n* 2 FETCH (RFC822 {{{}}}\r\n{})\r\nA3 OK done\r\n",
        literal.len(),
        literal
    );
    let (rest, login) = Response::parse(wire.as_bytes()).unwrap();
    assert!(matches!(
        login,
        Response::Done {
            status: Status::Ok,
            ..
        }
    ));
    let (rest, search) = Response::parse(rest).unwrap();
    assert_eq!(
        search,
        Response::MailboxData(MailboxDatum::Search(vec![1, 2]))
    );
    let (rest, Response::Fetch(2, attrs)) = Response::parse(rest).unwrap() else {
        panic!("fetch")
    };
    assert!(matches!(
        Response::parse(rest),
        Ok((
            [],
            Response::Done {
                status: Status::Ok,
                ..
            }
        ))
    ));
    let AttributeValue::Rfc822(Some(bytes)) = &attrs[0] else {
        panic!("literal")
    };
    let message = mail_parser::MessageParser::new()
        .parse(bytes.as_ref())
        .unwrap();
    assert_eq!(
        message.from().unwrap().first().unwrap().address(),
        Some("noreply@example.invalid")
    );
    assert_eq!(message.date().unwrap().day, 27);
    assert_eq!(message.subject(), Some("Bukti ✓"));
    assert_eq!(message.body_text(0).unwrap().trim(), "Test only");
    assert!(Response::parse(b"* 2 FETCH (RFC822 {5}\r\nabc").is_err());
}

#[test]
fn tls_loopback_trust_and_rejection() {
    use native_tls::{Certificate, Identity, TlsAcceptor, TlsConnector};
    let v = vector("tls");
    let cert = v["cert"].as_str().unwrap().as_bytes();
    let identity = Identity::from_pkcs8(cert, v["key"].as_str().unwrap().as_bytes()).unwrap();
    let acceptor = TlsAcceptor::new(identity).unwrap();
    let limit = Some(Duration::from_secs(5));
    for (domain, trust) in [
        ("localhost", true),
        ("wrong.invalid", true),
        ("localhost", false),
    ] {
        let listener = TcpListener::bind("127.0.0.1:0").unwrap();
        let tcp = TcpStream::connect(listener.local_addr().unwrap()).unwrap();
        let (server, _) = listener.accept().unwrap();
        for s in [&tcp, &server] {
            s.set_read_timeout(limit).unwrap();
            s.set_write_timeout(limit).unwrap();
        }
        let acceptor = acceptor.clone();
        let peer = thread::spawn(move || {
            if let Ok(mut stream) = acceptor.accept(server) {
                let _ = stream.write_all(b"* OK fixture\r\n");
            }
        });
        let mut builder = TlsConnector::builder();
        if trust {
            builder.add_root_certificate(Certificate::from_pem(cert).unwrap());
        }
        let result = builder.build().unwrap().connect(domain, tcp);
        if trust && domain == "localhost" {
            let mut stream = result.unwrap();
            let mut greeting = [0; 14];
            stream.read_exact(&mut greeting).unwrap();
            assert_eq!(&greeting, b"* OK fixture\r\n");
        } else {
            assert!(result.is_err());
        }
        peer.join().unwrap();
    }
}
