use super::*;
use io::Write;

pub(super) fn server(response: &str) -> String {
    use io::Read;
    use std::net::TcpListener;
    let listener = TcpListener::bind("127.0.0.1:0").unwrap();
    let url = format!("http://{}/", listener.local_addr().unwrap());
    let response = response.to_owned();
    std::thread::spawn(move || {
        let (mut client, _) = listener.accept().unwrap();
        let mut request = [0; 4096];
        let n = client.read(&mut request).unwrap();
        assert!(n > 0);
        write!(client, "HTTP/1.1 {response}").unwrap();
    });
    url
}

#[test]
#[ignore = "requires SharpCompress 0.48.1 test archives in target/p10-corpus"]
fn sharpcompress_samples() {
    let root = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../target/p10-corpus");
    let mut samples: Vec<_> = [
        "Rar.rar",
        "Rar.solid.rar",
        "Rar5.rar",
        "Rar5.solid.rar",
        "7Zip.nonsolid.7z",
        "7Zip.solid.7z",
    ]
    .iter()
    .map(|name| vec![root.join(name)])
    .collect();
    samples.push(
        (1..=6)
            .map(|i| root.join(format!("Rar.multi.part{i:02}.rar")))
            .collect(),
    );
    let reference = [
        "4d581d93d369f6e1c9b295ff38d82dabd577f927dfaf0c35818c015c85e322d9",
        "8557928804f57ecc340b3bb38b095a3607474ec8deb0076f316fcfe02b562106",
        "b251c7501fb0f55dd4a92feabe0a6f5733bc40a02679498155fae9b30138fc53",
    ];
    for files in samples {
        let tmp = tempfile::tempdir().unwrap();
        let stage = tmp.path().join("stage");
        let names = archive::extract(
            &files,
            &stage,
            42,
            "online-fix.me",
            &CancellationToken::new(),
        )
        .unwrap_or_else(|e| panic!("{files:?}: {e:?}"));
        let mut hashes: Vec<_> = names
            .iter()
            .map(|name| plugin::hash(&fs::read(stage.join(name)).unwrap()))
            .collect();
        hashes.sort();
        assert_eq!(hashes, reference);
    }
}

fn corpus() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR")).join("../../NexaPlay.SelfCheck/Fixtures")
}
#[test]
fn legacy_and_interrupted_backup() {
    let tmp = tempfile::tempdir().unwrap();
    let game = tmp.path();
    let token = CancellationToken::new();
    let dir = game.join(".nexaplay-onlinefix/42/backup");
    fs::create_dir_all(&dir).unwrap();
    fs::write(dir.join("test.bin"), b"early").unwrap();
    assert_eq!(journal::remove(game, 42, &token), Ok(Outcome::Removed));
    assert!(!journal::present(game, 42).unwrap());
    let log = game.join("nexaplay-fix-log-42.log");
    fs::write(game.join("test.bin"), b"inert").unwrap();
    fs::write(&log, "[FIX]\nFiles:\ntest.bin\n../outside\n[/FIX]").unwrap();
    assert!(journal::remove(game, 42, &token).is_err());
    assert!(game.join("test.bin").exists());
    fs::write(&log, "[FIX]\nFiles:\ntest.bin\n[/FIX]").unwrap();
    assert_eq!(
        journal::remove(game, 42, &token),
        Ok(Outcome::LegacyRemoved)
    );
    assert!(!game.join("test.bin").exists());
}
#[test]
fn encrypted_archives_and_split_rar() {
    let tmp = tempfile::tempdir().unwrap();
    for (file, password) in [
        ("plain.rar", "ignored"),
        ("default.rar", "online-fix.me"),
        ("default-headers.rar", "online-fix.me"),
        ("custom-headers.rar", "adi83geel"),
        ("default-aes.zip", "online-fix.me"),
        ("custom-headers.7z", "adi83geel"),
    ] {
        let files = [corpus().join("OnlineFix").join(file)];
        let dir = tmp.path().join(file);
        let names = archive::extract(&files, &dir, 42, password, &CancellationToken::new())
            .unwrap_or_else(|e| panic!("{file}: {e:?}"));
        assert_eq!(names.len(), 1);
        assert_eq!(
            fs::read(dir.join(&names[0])).unwrap(),
            b"Online-Fix password fixture.\n"
        );
        if file != "plain.rar" {
            assert!(
                archive::extract(
                    &files,
                    &dir.with_extension(format!("{file}.wrong")),
                    42,
                    "wrong",
                    &CancellationToken::new()
                )
                .is_err()
            )
        }
    }
    let files = ["fixture.part2.rar", "fixture.part1.rar"].map(|f| corpus().join("Bypass").join(f));
    let dir = tmp.path().join("split");
    let names = archive::extract(
        &files,
        &dir,
        42,
        "nexaplay-fixture",
        &CancellationToken::new(),
    )
    .unwrap();
    assert_eq!(
        fs::read(dir.join(&names[0])).unwrap(),
        fs::read(corpus().join("Bypass/fixture.txt")).unwrap()
    );
    assert!(
        archive::extract(
            &files[1..],
            &tmp.path().join("missing"),
            42,
            "nexaplay-fixture",
            &CancellationToken::new()
        )
        .is_err()
    );
}

fn zip_file(file: &Path, names: &[&str]) {
    let mut z = zip::ZipWriter::new(fs::File::create(file).unwrap());
    for name in names {
        z.start_file(
            *name,
            zip::write::SimpleFileOptions::default()
                .compression_method(zip::CompressionMethod::Stored),
        )
        .unwrap();
        z.write_all(b"\xff<appId>").unwrap();
    }
    z.finish().unwrap();
}

#[test]
fn zip_staging_bounds_paths_and_corrupt_bytes() {
    let tmp = tempfile::tempdir().unwrap();
    let file = tmp.path().join("x.zip");
    let token = CancellationToken::new();
    let extract = |folder: &str| {
        archive::extract(
            std::slice::from_ref(&file),
            &tmp.path().join(folder),
            42,
            "default",
            &token,
        )
    };
    for (i, name) in [
        "../x",
        "/x",
        "a:stream",
        "C:/dir",
        "AUX.txt",
        "a.",
        "file ",
        ".nexaplay-onlinefix/42/x",
        "nexaplay-fix-log-42.log",
        "42/CON",
        "42/X",
    ]
    .iter()
    .enumerate()
    {
        zip_file(&file, &["42/x", name]);
        assert!(extract(&i.to_string()).is_err(), "{name}");
    }
    zip_file(&file, &["42/unsteam.ini", "42/other"]);
    extract("good").unwrap();
    assert_eq!(
        fs::read(tmp.path().join("good/unsteam.ini")).unwrap(),
        b"\xff42"
    );
    let mut bytes = fs::read(&file).unwrap();
    let i = bytes.windows(7).position(|s| s == b"<appId>").unwrap();
    bytes[i] ^= 1;
    fs::write(&file, bytes).unwrap();
    assert!(extract("crc").is_err());
}

#[test]
fn interrupted_commit_cancel_restore_and_user_protection() {
    let tmp = tempfile::tempdir().unwrap();
    let game = tmp.path();
    let stage = game.join("stage");
    fs::create_dir(&stage).unwrap();
    let names = ["a".to_owned(), "b".to_owned()];
    for file in &names {
        fs::write(stage.join(file), b"new").unwrap()
    }
    fs::write(game.join("a"), b"old").unwrap();
    let token = CancellationToken::new();
    let cancelling = token.clone();
    assert_eq!(
        journal::install(game, 42, &stage, &names, &token, &move |_| cancelling
            .cancel()),
        Err(Error::Cancelled)
    );
    assert_eq!(fs::read(game.join("a")).unwrap(), b"old");
    assert!(!journal::present(game, 42).unwrap());
    let token = CancellationToken::new();
    journal::install(game, 42, &stage, &names, &token, &|_| {}).unwrap();
    let state = game.join(".nexaplay-onlinefix/42");
    let log = state.join("transaction.json");
    let data = fs::read_to_string(&log).unwrap();
    assert!(data.contains("Applied"));
    fs::write(&log, data.replace("Applied", "Applying")).unwrap();
    fs::write(game.join("b"), b"user").unwrap();
    assert_eq!(journal::remove(game, 42, &token), Err(Error::Modified));
    fs::write(game.join("b"), b"new").unwrap();
    fs::write(state.join("backup/a"), b"bad").unwrap();
    assert_eq!(journal::remove(game, 42, &token), Err(Error::Recovery));
    fs::write(state.join("backup/a"), b"old").unwrap();
    #[cfg(windows)]
    {
        use std::os::windows::fs::OpenOptionsExt;
        let lock = fs::OpenOptions::new()
            .read(true)
            .share_mode(0)
            .open(game.join("b"))
            .unwrap();
        assert_eq!(journal::remove(game, 42, &token), Err(Error::Locked));
        drop(lock);
    }
    assert!(log.exists());
    assert_eq!(journal::remove(game, 42, &token), Ok(Outcome::Removed));
    assert_eq!(fs::read(game.join("a")).unwrap(), b"old");
    assert!(!game.join("b").exists());
}
