use super::*;
use std::fs;
mod copy_first;

pub(super) fn fixture(path: &Path) {
    let connection = Connection::open(path).unwrap();
    connection.execute_batch(
            "CREATE TABLE catalog_meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
             INSERT INTO catalog_meta VALUES ('catalog_version', '7');
             CREATE TABLE games(
               appid INTEGER PRIMARY KEY, name TEXT NOT NULL, normalized_name TEXT NOT NULL,
               library_capsule TEXT, genre TEXT NOT NULL, price_normalized INTEGER NOT NULL,
               price_display TEXT NOT NULL, protection INTEGER NOT NULL, tier TEXT NOT NULL,
               pc_requirements TEXT NOT NULL, has_denuvo INTEGER NOT NULL DEFAULT 0,
               requires_third_party INTEGER NOT NULL DEFAULT 0);
             CREATE INDEX idx_games_price ON games(price_normalized);
             INSERT INTO games VALUES
               (10,'Alpha Game','alpha game','https://img/10','[\"Action\"]',200000,'Rp 200.000',0,'premium','{}',0,0),
               (20,'Beta Game','beta game','https://img/20','[\"RPG\"]',150000,'Rp 150.000',1,'premium','{}',1,0),
               (30,'Café Racer','cafe racer','https://img/30','[\"Racing\"]',90000,'Rp 90.000',0,'standard','{}',0,1),
               (40,'Delta','delta','', '[\"Action\"]',110000,'Rp 110.000',0,'standard','{}',0,0);",
        )
        .unwrap();
}

#[test]
fn copies_seed_without_mutating_source_and_installs_overrides() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    let runtime = dir.path().join("profile/catalog.sqlite");
    let source_before = fs::read(&seed).unwrap();
    let store = CatalogStore::open(&runtime, &seed).unwrap();
    assert!(store.runtime_path().is_file());
    assert_eq!(fs::read(seed).unwrap(), source_before);
    let connection = Connection::open(runtime).unwrap();
    assert_eq!(
        connection
            .query_row("SELECT COUNT(*) FROM catalog_runtime_overrides", [], |r| {
                r.get::<_, i64>(0)
            })
            .unwrap(),
        0
    );
}

#[test]
fn search_filter_and_pagination_use_effective_rows() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    let store = CatalogStore::open(&dir.path().join("catalog.sqlite"), &seed).unwrap();
    let page = store
        .query(&CatalogQuery {
            schema_version: 1,
            search: "cafe".into(),
            premium: None,
            protection: None,
            genres: vec![],
            apply_default_price_floor: false,
            offset: 0,
            limit: 10,
            order_seed: 1,
        })
        .unwrap();
    assert_eq!(page.items[0].app_id, 30);
    let page = store
        .query(&CatalogQuery {
            schema_version: 1,
            search: "".into(),
            premium: Some(true),
            protection: None,
            genres: vec![],
            apply_default_price_floor: false,
            offset: 1,
            limit: 1,
            order_seed: 1,
        })
        .unwrap();
    assert_eq!(page.total_count, 2);
    assert_eq!(page.items.len(), 1);
}

#[test]
fn exact_app_id_preserves_version_filters_overrides_and_offset() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    let store = CatalogStore::open(&dir.path().join("catalog.sqlite"), &seed).unwrap();
    let mut query = CatalogQuery {
        schema_version: 1,
        search: " 0030 ".into(),
        premium: None,
        protection: None,
        genres: vec![],
        apply_default_price_floor: true,
        offset: 0,
        limit: 1,
        order_seed: 1,
    };
    let page = store.query(&query).unwrap();
    assert_eq!(page.catalog_version, 7);
    assert_eq!(page.items[0].app_id, 30);
    Connection::open(store.runtime_path())
        .unwrap()
        .execute_batch(
            "UPDATE catalog_meta SET value='8' WHERE key='catalog_version';
         INSERT INTO catalog_runtime_overrides(appid, name, tier, protection, genre)
         VALUES (30, 'Alias', 'premium', 1, '[\"Action\"]');",
        )
        .unwrap();
    query.premium = Some(true);
    query.protection = Some(true);
    query.genres = vec!["Action".into()];
    let page = store.query(&query).unwrap();
    assert_eq!(page.catalog_version, 8);
    assert_eq!(page.total_count, 1);
    assert_eq!(page.items[0].name, "Alias");
    query.offset = 1;
    let page = store.query(&query).unwrap();
    assert_eq!(page.total_count, 1);
    assert!(page.items.is_empty());
    query.offset = 0;
    query.genres = vec!["Racing".into()];
    assert_eq!(store.query(&query).unwrap().total_count, 0);
    query.genres.clear();
    query.search = "999".into();
    let page = store.query(&query).unwrap();
    assert_eq!(page.catalog_version, 8);
    assert_eq!(page.total_count, 0);
    assert!(page.items.is_empty());
}

#[test]
fn corrupt_seed_is_rejected() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("bad.sqlite");
    fs::write(&seed, b"not sqlite").unwrap();
    assert!(matches!(
        CatalogStore::open(&dir.path().join("catalog.sqlite"), &seed),
        Err(CatalogError::Corrupt)
    ));
}

#[test]
fn empty_catalog_seed_is_rejected_without_publishing_runtime() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("empty.sqlite");
    let runtime = dir.path().join("catalog.sqlite");
    let connection = Connection::open(&seed).unwrap();
    connection
        .execute_batch(
            "CREATE TABLE catalog_meta(key TEXT PRIMARY KEY, value TEXT NOT NULL);
             INSERT INTO catalog_meta VALUES ('catalog_version', '7');
             CREATE TABLE games(appid INTEGER PRIMARY KEY, name TEXT NOT NULL,
               normalized_name TEXT NOT NULL, library_capsule TEXT, genre TEXT NOT NULL,
               price_normalized INTEGER NOT NULL, price_display TEXT NOT NULL,
               protection INTEGER NOT NULL, tier TEXT NOT NULL, pc_requirements TEXT NOT NULL);",
        )
        .unwrap();
    assert_eq!(
        CatalogStore::open(&runtime, &seed).unwrap_err(),
        CatalogError::InvalidSchema
    );
    assert!(!runtime.exists());
}

pub(super) fn query(search: &str) -> CatalogQuery {
    CatalogQuery {
        schema_version: 1,
        search: search.into(),
        premium: None,
        protection: None,
        genres: vec![],
        apply_default_price_floor: true,
        offset: 0,
        limit: 5,
        order_seed: 20260914,
    }
}

#[test]
fn invalid_schema_missing_seed_and_corrupt_copy_are_not_empty_pages() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    let path = dir.path().join("runtime.sqlite");
    assert_eq!(
        CatalogStore::open(&path, &seed).unwrap_err(),
        CatalogError::MissingSeed
    );
    drop(Connection::open(&seed).unwrap());
    assert_eq!(
        CatalogStore::open(&path, &seed).unwrap_err(),
        CatalogError::InvalidSchema
    );
    assert!(!path.exists());
    fixture(&seed);
    assert_eq!(
        CatalogStore::open(&seed, &seed).unwrap_err(),
        CatalogError::Io
    );
    fs::write(&path, b"bad sqlite").unwrap();
    assert!(CatalogStore::open(&path, &seed).is_ok());
}

#[test]
fn corrupt_runtime_is_archived_before_seed_recovery() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    let runtime = dir.path().join("catalog.sqlite");
    fixture(&seed);
    fs::write(&runtime, b"corrupt runtime").unwrap();

    let store = CatalogStore::open(&runtime, &seed).unwrap();
    assert!(store.runtime_path().is_file());
    let archived = fs::read_dir(dir.path())
        .unwrap()
        .filter_map(Result::ok)
        .map(|entry| entry.file_name().to_string_lossy().into_owned())
        .find(|name| name.starts_with("catalog.corrupt.") && name.ends_with(".sqlite"));
    assert!(archived.is_some());
    assert_eq!(
        Connection::open(runtime)
            .unwrap()
            .query_row(
                "SELECT value FROM catalog_meta WHERE key='catalog_version'",
                [],
                |r| r.get::<_, String>(0)
            )
            .unwrap(),
        "7"
    );
}

#[test]
fn legacy_flags_overlay_batch_order_and_search() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    Connection::open(&seed).unwrap().execute_batch(
        "ALTER TABLE games DROP COLUMN has_denuvo; ALTER TABLE games DROP COLUMN requires_third_party;").unwrap();
    let store = CatalogStore::open(&dir.path().join("runtime.sqlite"), &seed).unwrap();
    assert!(store.query(&query("20")).unwrap().items[0].has_denuvo);
    let db = Connection::open(store.runtime_path()).unwrap();
    db.execute_batch("INSERT INTO catalog_meta VALUES('steam_sharing_flags','1');")
        .unwrap();
    assert!(!store.query(&query("20")).unwrap().items[0].has_denuvo);
    db.execute_batch("INSERT INTO catalog_runtime_overrides(appid,name,normalized_name,protection,has_denuvo,requires_third_party,tier,price_normalized,genre)
         VALUES (30,'Caf\u{e9}-Special','cafe special',1,0,1,'premium',135000,'[\"Action\"]');
         INSERT INTO catalog_runtime_overrides(appid,library_capsule) VALUES (10,'   '),(40,'fixture');").unwrap();
    db.execute_batch("INSERT INTO catalog_runtime_overrides(appid,has_denuvo) VALUES(999,1)")
        .unwrap();
    let index = store.listing_index(&[999, 10, 30, 30]).unwrap();
    assert_eq!(index.len(), 3);
    assert!(index[&999].premium && index[&999].has_denuvo);
    assert_eq!(index[&999].name, "App 999");
    assert!(index[&30].requires_third_party && !index[&30].has_denuvo);
    assert_eq!(
        store.effective_protection(&[30, 999, 10, 30]).unwrap(),
        HashMap::from([(10, false), (30, true)])
    );
    let cards = store.lookup(&[40, 999, 30, 40]).unwrap();
    assert_eq!(
        cards.iter().map(|c| c.app_id).collect::<Vec<_>>(),
        [40, 30, 40]
    );
    assert!(cards[1].protection && !cards[1].has_denuvo && cards[1].requires_third_party);
    assert_eq!(store.lookup(&[30; 801]).unwrap().len(), 801);
    assert!(store.lookup(&[]).unwrap().is_empty());
    for search in [
        " +30 ",
        "af",
        "CAFE-Special",
        "caf\u{e9}",
        "caf\u{65}\u{301}",
        "spe",
    ] {
        let page = store.query(&query(search)).unwrap();
        assert_eq!(page.total_count, 1, "{search}");
        assert_eq!(page.items[0].name, "Caf\u{e9}-Special");
    }
    assert_eq!(store.query(&query("racer")).unwrap().total_count, 0);
    let mut request = query("");
    let page = store.query(&request).unwrap();
    assert_eq!(page.total_count, 3);
    assert!(page.items.iter().any(|item| item.app_id == 40));
    request.premium = Some(true);
    request.protection = Some(true);
    request.genres = vec!["Action".into(), "Adventure".into()];
    let page = store.query(&request).unwrap();
    assert_eq!(page.total_count, 1);
    assert_eq!(page.items[0].app_id, 30);
}

#[test]
fn daily_rotation_and_cancellation() {
    let dir = tempfile::tempdir().unwrap();
    let seed = dir.path().join("seed.sqlite");
    fixture(&seed);
    Connection::open(&seed).unwrap().execute_batch(
        "WITH RECURSIVE ids(i) AS (VALUES (1) UNION ALL SELECT i+1 FROM ids WHERE i<100)
         INSERT INTO games SELECT 100+i,'Title','title','poster','[]',100000+(i%5)*75000,'Rp',0,'standard','{}',0,0 FROM ids;"
    ).unwrap();
    let store = CatalogStore::open(&dir.path().join("runtime.sqlite"), &seed).unwrap();
    assert!(store.query_cancellable(&query(""), || true).is_err());
    let read = |day| {
        let mut ids = vec![];
        let mut band = 0;
        for offset in (0..=105).step_by(5) {
            let page = store
                .query(&CatalogQuery {
                    order_seed: day,
                    offset,
                    ..query("")
                })
                .unwrap();
            assert_eq!(page.total_count, 102);
            for card in page.items {
                assert!(price_band(card.price_normalized) >= band);
                band = price_band(card.price_normalized);
                assert!(!ids.contains(&card.app_id));
                ids.push(card.app_id);
            }
        }
        assert_eq!(ids.len(), 102);
        ids
    };
    let first = read(20260914);
    assert_eq!(first, read(20260914));
    assert_ne!(first, read(20260915));
    assert_eq!(
        [99999, 135000, 180000, 250000, 350000].map(price_band),
        [4, 3, 2, 1, 0]
    );
}
