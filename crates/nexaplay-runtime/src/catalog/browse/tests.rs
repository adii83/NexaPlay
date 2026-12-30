use super::*;
use crate::catalog::tests::fixture;
use rusqlite::{Connection, params};

fn setup() -> (tempfile::TempDir, CatalogStore) {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    let store = CatalogStore::open(&dir.path().join("catalog.sqlite"), &seed).unwrap();
    let db = Connection::open(store.runtime_path()).unwrap();
    for (kind, body) in [
        ("appid_populer", json!([30, 999, 10, 30, 20])),
        (
            "new_fix_games",
            json!([40, 10, 30, 20, 50, 60, 70, 80, 90, 100, 110, 120, 130]),
        ),
        (
            "fix_games",
            json!({"games":[
                {"appid":"10","title":"Alpha","category":"denuvo","target_appid":40,"premium":true,
                "files":[{"part":1,"filename":"test.zip","gdrive_url":"https://fixture.test/test.zip"}]},
                {"appid":10,"title":"Béta","category":"denuvo","publisher":"Atlas","premium":false},
                {"appid":20,"title":"Other","category":"ea"},
                {"appid":30,"title":"Hidden","category":"steam-account"}
            ]}),
        ),
        (
            "steam_games",
            json!([
                {"appid":20,"title":"Steam A","category":"steam-sharing","username":"private-user","password":"private-pass"},
                {"appid":20,"title":"Steam B","protection":false},
                {"appid":30,"title":"Steam C","protection":true}
            ]),
        ),
        ("website_index", json!([20, 40])),
    ] {
        db.execute(
            "INSERT INTO migration_sources(kind,origin,body) VALUES(?1,'fixture',?2)",
            params![kind, body.to_string()],
        )
        .unwrap();
    }
    (dir, store)
}
fn bypass(group: &str, search: &str) -> Request {
    Request::Bypass {
        category: group.into(),
        search: search.into(),
        standard: true,
        premium: true,
        page: 1,
        limit: 10,
        day: 20261229,
    }
}

#[test]
fn package_requires_exact_selection_and_plan() {
    use crate::license::Plan;
    let (dir, store) = setup();
    let page = store
        .browse(&bypass("denuvo", "alpha"), dir.path())
        .unwrap();
    let mut sel: Selection = serde_json::from_value(page["items"][0]["selection"].clone()).unwrap();
    assert!(store.bypass_package(10, sel, Plan::Premium).is_ok());
    assert!(matches!(
        store.bypass_package(10, sel, Plan::Standard),
        Err(CatalogError::PremiumRequired)
    ));
    assert!(store.bypass_package(40, sel, Plan::Premium).is_err());
    sel.generation += 1;
    assert!(store.bypass_package(10, sel, Plan::Premium).is_err());
}
#[test]
fn home_preserves_order_and_limits_recent() {
    let (dir, store) = setup();
    let home = |offset| {
        store
            .browse(&Request::Home { offset, limit: 2 }, dir.path())
            .unwrap()
    };
    let first = home(0);
    assert_eq!(first["recent"].as_array().unwrap().len(), 12);
    assert_eq!(first["recent"][0]["name"], "Delta");
    assert_eq!(first["recent"][1]["name"], "Béta");
    assert_eq!(first["popular"][0]["appId"], 30);
    assert_eq!(first["popular"][1]["appId"], 10);
    assert_eq!(home(2)["popular"][0]["appId"], 20);
    let cache = dir.path().join("cache/details");
    fs::create_dir_all(&cache).unwrap();
    for id in [10, 130] {
        fs::write(
            cache.join(format!("{id}.json")),
            r#"{"assets":{"library_hero_2x":[{"url":"/logo.png"}]}}"#,
        )
        .unwrap();
    }
    assert_eq!(
        store.browse(&Request::RecentArt {}, dir.path()).unwrap(),
        json!({"10":"/logo.png"})
    );
    let fallback = store
        .browse(
            &Request::Detail {
                id: 40,
                selection: None,
            },
            dir.path(),
        )
        .unwrap();
    assert_eq!(fallback["routes"][0]["name"], "Alpha");
}

#[test]
fn duplicate_selection_and_generation_are_bound_to_the_exact_row() {
    let (dir, store) = setup();
    let read = |r| store.browse(&r, dir.path());
    let page = read(bypass("denuvo", "")).unwrap();
    assert_eq!(page["total"], 2);
    let selection = Some(serde_json::from_value(page["items"][1]["selection"].clone()).unwrap());
    let detail = |id| read(Request::Detail { id, selection });
    assert_eq!(detail(10).unwrap()["entry"]["name"], "Béta");
    assert_eq!(detail(20), Err(CatalogError::Cancelled));
    assert_eq!(read(bypass("all", "beta")).unwrap()["total"], 1);
    assert_eq!(read(bypass("denuvo", "atlas")).unwrap()["total"], 1);
    let db = Connection::open(store.runtime_path()).unwrap();
    db.execute("UPDATE migration_state SET generation=generation+1", [])
        .unwrap();
    assert_eq!(detail(10), Err(CatalogError::Cancelled));
}

#[test]
fn sharing_precedence_tier_and_no_account_material() {
    let (dir, store) = setup();
    let read = |group| store.browse(&bypass(group, ""), dir.path()).unwrap();
    assert_eq!(read("all")["total"], 3);
    assert_eq!(read("ea")["total"], 1);
    assert_eq!(read(category::THIRD_PARTY)["items"][0]["name"], "Steam C");
    assert_eq!(read(category::ACCOUNT)["total"], 2);
    let denuvo = read(category::BYPASS);
    assert_eq!(denuvo["total"], 2);
    assert!(!denuvo.to_string().contains("private-"));
    let mut r = bypass("denuvo", "");
    if let Request::Bypass { premium, .. } = &mut r {
        *premium = false
    }
    let page = store.browse(&r, dir.path()).unwrap();
    assert_eq!(page["total"], 1);
    assert_eq!(page["items"][0]["name"], "Béta");
}

#[test]
fn library_read_only_dedup_suspended_disabled_and_missing_metadata() {
    let (dir, store) = setup();
    let root = dir.path();
    for path in [
        "steam-fixture/config/lua/10.lua",
        "steam-fixture/config/stplug-in/10.LUA",
        "plugin-fixture/suspended-lua/config/lua/20.lua",
        "plugin-fixture/suspended-lua/config/stplug-in/999.lua",
        "steam-fixture/config/lua/30.lua.disabled",
        "steam-fixture/config/lua/0.lua",
        "steam-fixture/config/lua/+100.lua",
        "steam-fixture/config/lua/sub/40.lua",
        "steam-fixture/steamapps/appmanifest_40.acf",
        "steam-fixture/applied/10.flag",
    ] {
        let file = root.join(path);
        fs::create_dir_all(file.parent().unwrap()).unwrap();
        fs::write(file, "untouched").unwrap();
    }
    let list = |s: &str| {
        store
            .browse(
                &Request::Library {
                    search: s.into(),
                    page: 99,
                },
                root,
            )
            .unwrap()
    };
    assert_eq!(list("")["total"], 3);
    assert_eq!(list("10")["fixed"], 1);
    assert_eq!(list("beta")["items"][0]["appId"], 20);
    assert_eq!(list("999")["items"][0]["name"], "App 999");
    assert_eq!(list("30")["total"], 0);
    let detail = store
        .browse(
            &Request::Detail {
                id: 30,
                selection: None,
            },
            root,
        )
        .unwrap();
    assert_eq!(detail["installed"], true);
    assert_eq!(
        fs::read_to_string(root.join("steam-fixture/config/lua/10.lua")).unwrap(),
        "untouched"
    );
}

#[test]
fn standard_can_list_but_cannot_open_sharing_and_reset_revokes_selection() {
    use crate::license::Plan;
    let (dir, store) = setup();
    let root = dir.path();
    let page = store
        .browse_for(&bypass(category::BYPASS, "Steam A"), root, Plan::Standard)
        .unwrap();
    let selection = Some(serde_json::from_value(page["items"][0]["selection"].clone()).unwrap());
    let detail = Request::Detail { id: 20, selection };
    assert_eq!(
        store.browse_for(&detail, root, Plan::Standard),
        Err(CatalogError::PremiumRequired)
    );
    assert!(store.browse_for(&detail, root, Plan::Premium).is_ok());
    let game = store
        .browse_for(
            &Request::Detail {
                id: 10,
                selection: None,
            },
            root,
            Plan::Standard,
        )
        .unwrap();
    assert_eq!(game["premiumRequired"], true);
    let game = Request::Detail {
        id: 30,
        selection: None,
    };
    let sharing = store.browse_for(&game, root, Plan::Standard).unwrap();
    assert_eq!(sharing["protectedSharing"], false);
    let writer = Connection::open(store.runtime_path()).unwrap();
    writer
        .execute("UPDATE games SET protection = 1 WHERE appid=30", [])
        .unwrap();
    let sharing = store.browse_for(&game, root, Plan::Standard).unwrap();
    assert_eq!(sharing["protectedSharing"], true);
    store.reset_data(&root.join("seed.sqlite")).unwrap();
    assert_eq!(
        store.browse_for(&detail, root, Plan::Premium),
        Err(CatalogError::Cancelled)
    );
    assert_eq!(store.browse(&bypass("all", ""), root).unwrap()["total"], 0);
}

#[test]
fn selection_separates_website_variants_from_native_on_same_app() {
    use crate::{license::Plan, sharing::Source};
    let (dir, store) = setup();
    let db = Connection::open(store.runtime_path()).unwrap();
    let feeds = [
        (
            "steam_games",
            json!([{"appid":20,"title":"Native","poster":"/logo.png","username":"test1","password":"private","dapatkan_kode":false},{"appid":20,"title":"Native 2","username":"test2"}]),
        ),
        (
            "website_index",
            json!({"api_version":1,"cards":[
            {"appid":20,"access_id":"11111111-1111-1111-1111-111111111111","account_id":null,"category":"regular"},
            {"appid":20,"access_id":"22222222-2222-2222-2222-222222222222","account_id":null,"category":"third-party"}
            ]}),
        ),
    ];
    for (kind, body) in feeds {
        db.execute(
            "UPDATE migration_sources SET body=? WHERE kind=?",
            params![body.to_string(), kind],
        )
        .unwrap();
    }
    let list = |cat| {
        store
            .browse_for(&bypass(cat, ""), dir.path(), Plan::Standard)
            .unwrap()
    };
    let resolve = |row: &Value, plan| {
        store.sharing_source(
            20,
            serde_json::from_value(row["selection"].clone()).unwrap(),
            plan,
        )
    };
    for cat in [category::ACCOUNT, category::THIRD_PARTY] {
        let page = list(cat);
        assert_eq!(page["total"], 1);
        let card = &page["items"][0];
        assert_eq!(card["poster"], "/logo.png");
        assert_eq!(card["name"], "Beta Game");
        assert!(matches!(
            resolve(card, Plan::Standard),
            Err(CatalogError::PremiumRequired)
        ));
        assert!(matches!(
            resolve(card, Plan::Premium),
            Ok(Source::Website { .. })
        ));
    }
    let page = list(category::BYPASS);
    assert_eq!(page["total"], 2);
    let rows = page["items"].as_array().unwrap();
    let a = resolve(&rows[0], Plan::Premium)
        .unwrap()
        .accounts(20, &Value::Null)
        .unwrap();
    let b = resolve(&rows[1], Plan::Premium)
        .unwrap()
        .accounts(20, &Value::Null)
        .unwrap();
    assert_ne!(a[0].pin, b[0].pin);
    assert_eq!(a[0].status, "not_required");
    assert!(!json!(a).to_string().contains("private"));
    db.execute("UPDATE migration_state SET generation=generation+1", [])
        .unwrap();
    assert!(matches!(
        resolve(&rows[0], Plan::Premium),
        Err(CatalogError::Cancelled)
    ));
}
