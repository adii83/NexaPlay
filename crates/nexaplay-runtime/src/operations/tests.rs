use super::*;
use platform::*;
pub(super) fn profile() -> (tempfile::TempDir, MigrationProfile) {
    let tmp = tempfile::tempdir().unwrap();
    let profile = MigrationProfile::new(tmp.path()).unwrap();
    profile.initialize().unwrap();
    (tmp, profile)
}
#[test]
fn steam_layout_vdf_and_launch_policy() {
    let (_dir, p) = profile();
    let steam = p.root().join("steam-fixture");
    let lib = steam.join("second");
    fs::create_dir_all(lib.join("steamapps/common/A")).unwrap();
    fs::create_dir_all(steam.join("steamapps")).unwrap();
    fs::write(
        steam.join("steamapps/libraryfolders.vdf"),
        format!(
            "\"path\" \"{}\"",
            lib.display().to_string().replace('\\', "\\\\")
        ),
    )
    .unwrap();
    fs::write(
        lib.join("steamapps/appmanifest_20.acf"),
        "\"appid\" \"20\"\n\"installdir\" \"A\"",
    )
    .unwrap();
    assert_eq!(
        installed_folder(&p, 20).unwrap().unwrap(),
        lib.join("steamapps/common/A")
    );
    assert!(manifest(&p, 10).unwrap().is_none());
    assert_eq!(
        locate(
            p.root(),
            [None, Some("steam-fixture"), None, None],
            [Some("data"); 5]
        ),
        Some(steam)
    );
    assert!(shortcut(true, "game.exe") && !shortcut(true, "  ") && !shortcut(false, "game.exe"));
    let mut lines =
        "\"UserLocalConfigStore\"\n{\n\"Software\"\n{\n\"Valve\"\n{\n\"Steam\"\n{\n}\n}\n}\n}"
            .lines()
            .map(String::from)
            .collect();
    launch_options(&mut lines, 20, "old").unwrap();
    launch_options(&mut lines, 20, "a\\b\"c").unwrap();
    assert_eq!(
        lines.iter().filter(|l| l.contains("LaunchOptions")).count(),
        1
    );
    assert!(lines.iter().any(|l| l.ends_with(r#""a\\b\"c""#)));
    assert!(!lines.join("").contains("old"));
}
#[test]
fn lease_exclusion_cancel_release() {
    let (_dir, p) = profile();
    let t = CancellationToken::new();
    let enter = || Lease::acquire(p.root(), &t, Duration::ZERO);
    let lock = enter().unwrap();
    assert!(matches!(enter(), Err(Error::Busy)));
    t.cancel();
    assert!(matches!(enter(), Err(Error::Cancelled)));
    drop(lock);
    Lease::acquire(p.root(), &CancellationToken::new(), Duration::ZERO).unwrap();
}
#[test]
fn permissions_retry_and_protection() {
    let t = CancellationToken::new();
    let mut policy = PermissionPolicy::default();
    for code in [32, 33, 1224] {
        assert_eq!(
            Error::from(io::Error::from_raw_os_error(code)),
            Error::Locked
        )
    }
    for code in [5, 740, 1314] {
        assert_eq!(
            Error::from(io::Error::from_raw_os_error(code)),
            Error::Access
        )
    }
    assert_eq!(
        policy.run(Maintenance::Startup, &t, |e| Err(if e {
            Error::Declined
        } else {
            Error::Access
        })),
        Err(Error::Declined)
    );
    assert_eq!(
        policy.run(Maintenance::Startup, &t, |_| panic!()),
        Err(Error::Declined)
    );
    policy
        .run(Maintenance::Manual, &t, |e| {
            assert!(!e);
            Ok(())
        })
        .unwrap();
    policy
        .run(Maintenance::Bypass, &t, |e| {
            assert!(e);
            Ok(())
        })
        .unwrap();
    assert_eq!(
        retry_locked::<()>(&t, Duration::ZERO, || Err(Error::Locked)),
        Err(Error::Locked)
    );
    let scopes = [Scope::Components, Scope::PackageCache];
    assert_eq!(
        assess(Protection::Inactive, &scopes, |_| panic!()),
        Assessment::Skipped
    );
    assert_eq!(
        assess(Protection::Active, &scopes, |s| scopes.contains(&s)),
        Assessment::Verified
    );
    assert!(
        assess(Protection::Unknown, &scopes, |_| panic!())
            .recovery()
            .is_some()
    );
    assert_eq!(
        assess(Protection::Active, &scopes, |_| false),
        Assessment::Unverified
    );
}
#[test]
fn restart_pending_timeout_restore_and_cancel() {
    let (_dir, p) = profile();
    let t = CancellationToken::new();
    let mut steam = Fixture(p.root());
    coordinate(&mut steam, false, &t, Duration::ZERO, || Ok(())).unwrap();
    assert!(!steam.running().unwrap());
    fs::write(p.root().join("steam-fixture/pending"), []).unwrap();
    assert_eq!(
        coordinate(&mut steam, true, &t, Duration::ZERO, || Ok(())),
        Err(Error::Pending)
    );
    assert_eq!(
        coordinate(&mut steam, true, &t, Duration::ZERO, || panic!()),
        Err::<(), _>(Error::Timeout)
    );
    assert!(steam.running().unwrap());
    assert_eq!(
        coordinate(
            &mut steam,
            false,
            &t,
            Duration::from_secs(2),
            || Err::<(), _>(Error::Cancelled)
        ),
        Err(Error::Cancelled)
    );
    assert_eq!(
        fs::read(p.root().join("steam-fixture/running")).unwrap(),
        b"normal"
    );
}
#[test]
fn bounded_frames_version_and_nonce() {
    let (_dir, p) = profile();
    for s in [
        format!("{}\n", "x".repeat(1025)),
        format!(
            "{{\"kind\":\"Hello\",\"version\":2,\"nonce\":\"{}\"}}\n",
            "a".repeat(64)
        ),
        format!(
            "{{\"kind\":\"Hello\",\"version\":1,\"nonce\":\"{}\"}}\n{{\"kind\":\"Probe\",\"nonce\":\"x\"}}\n",
            "b".repeat(64)
        ),
    ] {
        assert!(
            helper::serve(
                io::Cursor::new(s.into_bytes()),
                Vec::new(),
                &p,
                Duration::from_secs(1)
            )
            .is_err()
        )
    }
}

fn archive(entries: &[(&str, &[u8])]) -> Vec<u8> {
    use io::Write;
    let mut writer = zip::ZipWriter::new(io::Cursor::new(Vec::new()));
    for (name, data) in entries {
        writer
            .start_file(*name, zip::write::SimpleFileOptions::default())
            .unwrap();
        writer.write_all(data).unwrap();
    }
    writer.finish().unwrap().into_inner()
}
fn put(root: &Path, name: &str, data: impl AsRef<[u8]>) {
    let file = root.join(name);
    fs::create_dir_all(file.parent().unwrap()).unwrap();
    fs::write(file, data).unwrap()
}
#[test]
fn provider_status_order_invalid_archive_and_cancel() {
    use serde_json::json;
    let config = json!({"api_list":[{"enabled":false,"url":"skip"},{"url":"s-<appid>"},{"url":"empty"},{"url":"invalid"},{"url":"ok-{appid}","success_code":"2xx"},{"url":"unused"}]});
    let t = CancellationToken::new();
    let mut calls = vec![];
    let valid = archive(&[("42.lua", b"body")]);
    let p = payload::chain(&config, 42, &t, |url| {
        calls.push(url.to_owned());
        Ok(match url {
            "s-42" => (201, valid.clone()),
            "empty" => (200, archive(&[("z.lua", b"")])),
            "invalid" => (200, vec![]),
            "ok-42" => (299, valid.clone()),
            _ => panic!(),
        })
    })
    .unwrap();
    assert_eq!(p.lua, b"body");
    assert_eq!(calls, ["s-42", "empty", "invalid", "ok-42"]);
    let mut n = 0;
    let err = payload::chain(&config, 42, &t, |_| {
        n += 1;
        t.cancel();
        Err(Error::Source)
    });
    assert!(matches!(err, Err(Error::Cancelled)));
    assert_eq!(n, 1);
}
#[test]
fn payload_matches_reference_bytes_and_rejects_bad_paths() {
    let t = CancellationToken::new();
    let raw = b"\xef\xbb\xbfhead\r\n addappid(42)\r\nadddlc(7)\nsetManifestid(1)\nDROP\n";
    let bytes = archive(&[
        ("z/42.lua", raw),
        ("a/42.lua", b"other"),
        ("__MACOSX/42.lua", b"ignore"),
        ("root/abc.manifest", b"\xff\x01"),
        ("1.lua", b"fallback"),
    ]);
    let footer = "-- Made with love by NexaPlay ID \u{1f5a4}\u{1f90d}";
    let p = payload::prepare(42, &bytes, Some("spin0zai"), &t).unwrap();
    assert_eq!(
        p.lua,
        format!(" addappid(42)\nadddlc(7)\nsetManifestid(1)\n\n{footer}").as_bytes()
    );
    assert_eq!(p.manifests["abc.manifest"], b"\xff\x01");
    let p = payload::prepare(42, &bytes, Some("standard"), &t).unwrap();
    assert_eq!(
        p.lua,
        format!("\u{feff}head\n addappid(42)\nadddlc(7)\nsetManifestid(1)\nDROP\n\n\n{footer}")
            .as_bytes()
    );
    for name in [
        "../42.lua",
        "x/CON.lua",
        "C:/42.lua",
        "x./42.lua",
        "\\escape\\42.lua",
        "f:ads",
        "a//1.lua",
    ] {
        assert!(
            payload::prepare(42, &archive(&[("1.lua", b"ok"), (name, b"a")]), None, &t).is_err(),
            "{name}"
        )
    }
    assert_eq!(
        payload::prepare(1, &archive(&[("42.lua", raw)]), None, &t)
            .unwrap()
            .lua,
        raw
    );
}
fn provider(root: &Path) {
    put(root, "plugin-fixture/providers/api.json", b"bad");
    put(
        root,
        "plugin-fixture/providers/public/data/api.json",
        b"bad",
    );
    put(
        root,
        "plugin-fixture/providers/data/api.json",
        br#"{"api_list":[{"url":"fixture://a-{appid}","success_code":206}]}"#,
    );
    put(root, "plugin-fixture/providers/a-42.status", "206");
    put(
        root,
        "plugin-fixture/providers/a-42.zip",
        archive(&[
            ("42.lua", b"\xef\xbb\xbfnew\r\n"),
            ("44_111.manifest", b"\xff\xfe"),
        ]),
    );
}
#[test]
fn add_restart_remove_and_guard() {
    let (_dir, p) = profile();
    provider(p.root());
    let t = CancellationToken::new();
    let run = |a| super::run(&p, a, &t);
    let root = p.root();
    put(root, "steam-fixture/running", "untouched");
    assert!(run(Action::Add { id: 42 }).unwrap().pending);
    for dest in lua(LIVE, 42) {
        assert_eq!(fs::read(root.join(dest)).unwrap(), b"\xef\xbb\xbfnew\r\n")
    }
    let marker = root.join("steam-fixture/running");
    assert_eq!(fs::read(&marker).unwrap(), b"untouched");
    assert!(!run(Action::Restart {}).unwrap().pending);
    assert_eq!(fs::read(marker).unwrap(), b"FlushConfig=1");
    let manifest = "steam-fixture/steamapps/appmanifest_42.acf";
    put(root, manifest, "installed");
    assert_eq!(
        run(Action::Remove { id: 42 }).unwrap_err(),
        Error::Installed
    );
    fs::remove_file(root.join(manifest)).unwrap();
    run(Action::Remove { id: 42 }).unwrap();
    for dest in lua(LIVE, 42) {
        assert!(!root.join(dest).exists())
    }
    assert_eq!(
        fs::read(root.join("steam-fixture/config/depotcache/44_111.manifest")).unwrap(),
        b"\xff\xfe"
    );
}
#[cfg(windows)]
#[test]
fn locked_second_write_rolls_back_on_cancel() {
    use std::os::windows::fs::OpenOptionsExt;
    let (_dir, p) = profile();
    let t = CancellationToken::new();
    let root = p.root();
    provider(root);
    for dest in lua(LIVE, 42) {
        put(root, &dest, "old")
    }
    let [locked, first] = lua(LIVE, 42);
    let _file = fs::OpenOptions::new()
        .read(true)
        .share_mode(0)
        .open(root.join(locked))
        .unwrap();
    std::thread::scope(|scope| {
        scope.spawn(|| {
            let start = Instant::now();
            while fs::read(root.join(&first)).ok().as_deref() != Some(b"\xef\xbb\xbfnew\r\n") {
                assert!(start.elapsed() < Duration::from_secs(4));
                std::thread::sleep(Duration::from_millis(10))
            }
            t.cancel()
        });
        assert_eq!(
            run(&p, Action::Add { id: 42 }, &t).unwrap_err(),
            Error::Cancelled
        );
    });
    assert_eq!(fs::read(root.join(first)).unwrap(), b"old");
    assert!(
        !root
            .join("steam-fixture/config/depotcache/44_111.manifest")
            .exists()
    );
    assert!(!root.join(SETTINGS).exists());
}
#[test]
fn journal_recovers_on_next_startup() {
    let (_dir, p) = profile();
    let root = p.root();
    let dest = &lua(LIVE, 42)[0];
    put(root, dest, "changed");
    put(root, "plugin-fixture/.txn-demo/0.old", "original");
    put(
        root,
        "plugin-fixture/rollback.json",
        serde_json::json!({"stage":".txn-demo","targets":[[dest,true]]}).to_string(),
    );
    run(&p, Action::Startup {}, &CancellationToken::new()).unwrap();
    assert_eq!(fs::read(root.join(dest)).unwrap(), b"original");
    assert!(!root.join("plugin-fixture/rollback.json").exists())
}

fn release(root: &Path, deployer: &[u8], group: &str, corrupt: bool) {
    use serde_json::json;
    let sha = plugin::hash;
    let cloud = sha(b"cloud");
    let boot: [(&str, &[u8]); 4] = [
        ("initialize.ps1", b"test"),
        ("Deploy-Local.ps1", deployer),
        ("dll/cloud_redirect.dll", b"cloud"),
        ("dll/cloud_redirect.dll.sha256", cloud.as_bytes()),
    ];
    let mut entries = boot.to_vec();
    entries.push(("game.bin", b"game"));
    let zip = archive(&entries);
    let manifest = json!({
 "schema":1,"version":"1.2.0","package":{"asset":"steam-components.zip","sha256":sha(&zip)},
 "managed_files":{"game.bin":sha(if corrupt{b"fake"}else{b"game"})},
 "bootstrap_files":boot.into_iter().map(|(k,v)|(k,sha(v))).collect::<BTreeMap<_,_>>(),
 "file_groups":{"game.bin":group}})
    .to_string();
    let asset = |name: &str, bytes: &[u8]| json!({"name":name,"digest":format!("sha256:{}",sha(bytes)),"browser_download_url":format!("https://github.com/adii83/steam-component/releases/download/v1/{name}")});
    let data = json!({"prerelease":false,"draft":false,"assets":[asset("steam-components.zip",&zip),asset("components-manifest.json",manifest.as_bytes())]});
    put(root, "plugin-fixture/release/steam-components.zip", zip);
    put(
        root,
        "plugin-fixture/release/components-manifest.json",
        manifest,
    );
    put(
        root,
        "plugin-fixture/release/release.json",
        data.to_string(),
    );
}
#[test]
fn plugin_hash_group_and_deployer_rejection_preserve_verified_package() {
    let (_dir, p) = profile();
    let root = p.root();
    let t = CancellationToken::new();
    release(root, b"fixture-deployer-v1", "steam_games", false);
    run(&p, Action::Startup {}, &t).unwrap();
    let cached = root.join("plugin-fixture/packages/components-manifest.json");
    let original = fs::read(&cached).unwrap();
    for (deployer, group, corrupt) in [
        ("untrusted", "shared", false),
        ("fixture-deployer-v1", "bad", false),
        ("fixture-deployer-v1", "shared", true),
    ] {
        release(root, deployer.as_bytes(), group, corrupt);
        assert_eq!(run(&p, Action::Health {}, &t).unwrap_err(), Error::Invalid);
        assert_eq!(fs::read(&cached).unwrap(), original);
    }
}
#[test]
fn pending_plugin_restart_and_startup_off_persist() {
    let (_dir, p) = profile();
    let root = p.root();
    let t = CancellationToken::new();
    release(root, b"fixture-deployer-v1", "steam_games", false);
    run(&p, Action::Startup {}, &t).unwrap();
    let mut state = State::load(root).unwrap();
    state.staged = Some([true, false, true]);
    put(root, SETTINGS, serde_json::to_vec(&state).unwrap());
    let status = run(&p, Action::Startup {}, &t).unwrap();
    assert!(status.pending && status.games);
    release(root, b"invalid", "steam_games", false);
    assert_eq!(run(&p, Action::Restart {}, &t).unwrap_err(), Error::Invalid);
    assert!(!root.join("steam-fixture/running").exists());
    assert!(State::load(root).unwrap().staged.is_some());
    release(root, b"fixture-deployer-v1", "steam_games", false);
    let status = run(&p, Action::Restart {}, &t).unwrap();
    assert!(!status.pending && !status.games);
    assert_eq!(
        fs::read(root.join("steam-fixture/running")).unwrap(),
        b"FlushConfig=1"
    );
    let status = run(&p, Action::Startup {}, &t).unwrap();
    assert!(!status.games && !root.join("plugin-fixture/components/game.bin").exists());
    assert_eq!(
        fs::read(root.join("steam-fixture/running")).unwrap(),
        b"FlushConfig=1"
    );
}
