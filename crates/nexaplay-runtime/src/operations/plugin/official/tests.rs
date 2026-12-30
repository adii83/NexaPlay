use super::*;
use serde_json::{Value, json};

fn metadata(pin: &str) -> (Value, Vec<u8>) {
    let sha = hash(b"test");
    let raw = serde_json::to_vec(&json!({
        "schema":1,"version":"1.2.3","package":{"asset":PACKAGE,"sha256":sha},
        "managed_files":{"demo.bin":sha},"file_groups":{"demo.bin":"steam_games"},
        "bootstrap_files":{BOOT[0]:sha,BOOT[1]:pin,BOOT[2]:sha,BOOT[3]:sha}
    }))
    .unwrap();
    let asset = |name: &str, bytes: &[u8]| {
        json!({
            "name":name,"digest":format!("sha256:{}",hash(bytes)),
            "url":"https://api.github.com/repos/adii83/steam-component/releases/assets/42",
            "browser_download_url":format!("https://github.com/adii83/steam-component/releases/download/1.2.3/{name}")
        })
    };
    (
        json!({"tag_name":"1.2.3","draft":false,"prerelease":false,
        "assets":[asset(MANIFEST,&raw),asset(PACKAGE,b"test")]}),
        raw,
    )
}

#[test]
fn official_and_fixture_pins_are_disjoint() {
    let fixture = hash(b"fixture-deployer-v1");
    for pin in [PIN, &fixture] {
        let (value, raw) = metadata(pin);
        let r: Release = serde_json::from_value(value).unwrap();
        assert_eq!(r.official_manifest(&raw).is_ok(), pin == PIN);
        assert_eq!(Manifest::parse(&raw, &fixture).is_ok(), pin == fixture);
    }
}
#[test]
fn reject_ambiguous_or_untrusted_assets() {
    let (good, raw) = metadata(PIN);
    let mut variants = vec![];
    for (key, bad) in [
        ("draft", json!(true)),
        ("prerelease", json!(true)),
        ("tag_name", json!("other")),
    ] {
        let mut doc = good.clone();
        doc[key] = bad;
        variants.push(doc);
    }
    for (key, bad) in [
        (
            "url",
            "https://api.github.com/repos/adii83/steam-component/releases/assets/../42",
        ),
        (
            "url",
            "https://api.github.com/repos/adii83/steam-component/releases/assets/42?bad",
        ),
        (
            "browser_download_url",
            "https://github.com/adii83/steam-component/releases/download/1.2.3/other",
        ),
        (
            "browser_download_url",
            "https://github.com.evil.invalid/adii83/steam-component/releases/download/1.2.3/components-manifest.json",
        ),
        ("digest", "sha256:0"),
    ] {
        let mut doc = good.clone();
        doc["assets"][0][key] = json!(bad);
        variants.push(doc);
    }
    let mut dup = good.clone();
    dup["assets"]
        .as_array_mut()
        .unwrap()
        .push(good["assets"][1].clone());
    variants.push(dup);
    for value in variants {
        let release: Release = serde_json::from_value(value).unwrap();
        assert!(release.official_manifest(&raw).is_err());
    }
    for url in [
        "https://github.com.invalid",
        "http://release-assets.githubusercontent.com/",
        "https://user@objects.githubusercontent.com/",
        "https://objects.githubusercontent.com:1234/",
    ] {
        assert!(!allowed_redirect(&Url::parse(url).unwrap()))
    }
}
#[test]
fn corrupt_candidate_cannot_replace_current() {
    let dir = tempfile::tempdir().unwrap();
    let profile = MigrationProfile::new(dir.path()).unwrap();
    profile.initialize().unwrap();
    let root = profile.root();
    let token = CancellationToken::new();
    let (metadata, raw) = metadata(PIN);
    let release = serde_json::to_vec(&metadata).unwrap();
    transaction::apply(
        root,
        Changes::from([(format!("{DIR}/{PACKAGE}"), Some(b"previous".to_vec()))]),
        &token,
    )
    .unwrap();
    candidate(root, &raw, &token).unwrap();
    for data in [b"bad digest".as_slice(), b"test"] {
        assert_eq!(
            promote(root, release.clone(), raw.clone(), data.to_vec(), &token),
            Err(Error::Invalid)
        );
        assert_eq!(cached(root, PACKAGE, 128).unwrap().unwrap(), b"previous");
        assert_eq!(
            cached(root, "candidate.json", 1 << 20).unwrap().unwrap(),
            raw
        );
    }
    assert!(!root.join("plugin-fixture/packages/release.json").exists());
}

#[tokio::test]
async fn cancelled_check_never_starts_transport() {
    let dir = tempfile::tempdir().unwrap();
    let profile = MigrationProfile::new(dir.path()).unwrap();
    let token = CancellationToken::new();
    token.cancel();
    assert_eq!(
        refresh_official(&profile, &token).await,
        Err(Error::Cancelled)
    );
}
