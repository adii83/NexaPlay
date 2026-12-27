#![cfg(windows)]
// Fixed repository corpus only. Read stdout, never write extracted paths or launch contents.
use sha2::{Digest, Sha256};
use std::{
    fs,
    path::{Path, PathBuf},
    process::{Command, Output, Stdio},
};

fn root() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("../../..")
        .canonicalize()
        .unwrap()
}

fn extract(file: &Path, password: &str) -> Output {
    let mut cmd = if file.extension().unwrap() == "rar" {
        let exe = root().join("NexaPlay/Assets/Tools/UnRAR.exe");
        let digest = Sha256::digest(fs::read(&exe).unwrap());
        assert_eq!(
            format!("{digest:x}"),
            "0d6b63ab2cf10c9b55eabc046580fcbf36c85f9459d3c2316493315674aadc72"
        );
        let mut cmd = Command::new(exe);
        cmd.args(["p", "-inul", "-cfg-", "-y"]);
        cmd
    } else {
        let mut cmd = Command::new(
            PathBuf::from(std::env::var_os("ProgramFiles").unwrap()).join("7-Zip/7z.exe"),
        );
        cmd.args(["x", "-so", "-y", "-bd"]);
        cmd
    };
    cmd.arg(format!("-p{password}"))
        .arg(file)
        .stdin(Stdio::null())
        .output()
        .unwrap()
}

#[test]
fn archive_formats_and_wrong_password() {
    let corpus = root().join("NexaPlay.SelfCheck/Fixtures/OnlineFix");
    for (name, password) in [
        ("plain.rar", "-"),
        ("default.rar", "online-fix.me"),
        ("default-headers.rar", "online-fix.me"),
        ("custom-headers.rar", "adi83geel"),
        ("default-aes.zip", "online-fix.me"),
        ("custom-headers.7z", "adi83geel"),
    ] {
        let file = corpus.join(name);
        let result = extract(&file, password);
        assert!(result.status.success(), "{name}: {}", result.status);
        assert_eq!(result.stdout, b"Online-Fix password fixture.\n", "{name}");
        if password != "-" {
            assert!(
                !extract(&file, "intentionally-wrong").status.success(),
                "{name}"
            );
        }
    }
}

#[test]
fn multipart_requires_both_volumes_and_intact_content() {
    let corpus = root().join("NexaPlay.SelfCheck/Fixtures/Bypass");
    let dir = tempfile::tempdir().unwrap();
    let first = dir.path().join("fixture.part1.rar");
    let second = dir.path().join("fixture.part2.rar");
    fs::copy(corpus.join("fixture.part1.rar"), &first).unwrap();
    let read = || extract(&first, "nexaplay-fixture");
    assert!(!read().status.success());
    fs::copy(corpus.join("fixture.part2.rar"), &second).unwrap();
    let valid = read();
    assert!(valid.status.success());
    assert_eq!(valid.stdout.len(), 106000);
    assert!(valid.stdout == fs::read(corpus.join("fixture.txt")).unwrap());
    let mut bytes = fs::read(&second).unwrap();
    bytes[1024] ^= 1;
    fs::write(second, bytes).unwrap();
    assert!(!read().status.success());
}
