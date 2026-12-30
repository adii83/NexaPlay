use nexaplay_runtime::catalog::{CatalogPage, CatalogQuery, CatalogStore};
use sha2::{Digest, Sha256};
use std::{env, fmt::Write, path::PathBuf, time::Instant};

fn query(id: &str) -> CatalogQuery {
    let (search, premium, protection, genres, floor) = match id {
        "premium" => ("", Some(true), None, vec![], false),
        "standard" => ("", Some(false), None, vec![], false),
        "denuvo" => ("", None, Some(true), vec![], false),
        "genre" => ("", None, None, vec!["Action".to_owned()], false),
        "combined" => ("", Some(true), Some(true), vec!["Action".to_owned()], false),
        "exactappid" => ("10", None, None, vec![], false),
        "substring" => ("war", None, None, vec![], false),
        "default" => ("", None, None, vec![], true),
        _ => panic!("unexpected baseline id"),
    };
    CatalogQuery {
        schema_version: 1,
        search: search.to_owned(),
        premium,
        protection,
        genres,
        apply_default_price_floor: floor,
        offset: 0,
        limit: 48,
        order_seed: 20261209,
    }
}

// Match tools/p00/Contracts/Program.cs field order and System.Text.Json escaping.
fn digest(page: &CatalogPage) -> String {
    #[derive(serde::Serialize)]
    #[serde(rename_all = "PascalCase")]
    struct Row<'a> {
        app_id: i32,
        name: &'a str,
        genre: String,
        price_normalized: i32,
        price_display: &'a str,
        protection: bool,
        catalog_tier: &'a str,
        library_capsule_url: Option<&'a str>,
    }
    let rows = page
        .items
        .iter()
        .map(|card| Row {
            app_id: card.app_id,
            name: &card.name,
            genre: card.genre.join(", "),
            price_normalized: card.price_normalized,
            price_display: &card.price_display,
            protection: card.protection,
            catalog_tier: if card.premium { "premium" } else { "standard" },
            library_capsule_url: card.library_capsule.as_deref(),
        })
        .collect::<Vec<_>>();
    let json = format!(
        r#"{{"TotalCount":{},"items":{}}}"#,
        page.total_count,
        serde_json::to_string(&rows).unwrap()
    );
    let mut encoded = String::new();
    for unit in json.replace("\\\"", "\\u0022").encode_utf16() {
        if unit > 126 || b"<>&'+\x60".contains(&(unit as u8)) {
            write!(encoded, "\\u{unit:04X}").unwrap();
        } else {
            encoded.push(unit as u8 as char);
        }
    }
    let mut hash = String::new();
    for byte in Sha256::digest(encoded) {
        write!(hash, "{byte:02x}").unwrap();
    }
    hash
}

fn main() {
    let seed = PathBuf::from(env::args_os().nth(1).expect("seed path required"));
    let baseline: serde_json::Value = serde_json::from_str(include_str!(
        "../../../docs/ai/checkpoints/assets/2026-12-09-p00/query-baseline.json"
    ))
    .unwrap();
    let root = tempfile::tempdir().unwrap();
    let store = CatalogStore::open(&root.path().join("catalog.sqlite"), &seed).unwrap();
    let mut output = Vec::new();
    for reference in baseline["queries"].as_array().unwrap() {
        let id = reference["id"].as_str().unwrap();
        let query = query(id);
        for _ in 0..3 {
            store.query(&query).unwrap();
        }
        let mut samples = Vec::new();
        let mut fingerprint = None;
        let mut page = None;
        for _ in 0..30 {
            let start = Instant::now();
            let result = store.query(&query).unwrap();
            samples.push(start.elapsed().as_secs_f64() * 1000.0);
            let hash = digest(&result);
            assert_eq!(fingerprint.get_or_insert_with(|| hash.clone()), &hash);
            page = Some(result);
        }
        let result = page.unwrap();
        let mut ordered = samples.clone();
        ordered.sort_by(f64::total_cmp);
        let hash = fingerprint.unwrap();
        output.push(serde_json::json!({
            "id": id, "samplesMs": samples, "warmup": 3,
            "medianMs": (ordered[14]+ordered[15])/2.0,
            "p95Ms": ordered[28],
            "totalCount": result.total_count, "catalogVersion": result.catalog_version,
            "returnedRows": result.items.len(),
            "resultSha256": hash,
            "parity": reference["resultSha256"] == hash && reference["totalCount"] == result.total_count && reference["returnedRows"] == result.items.len(),
            "speedPass": ordered[28] <= reference["p95Ms"].as_f64().unwrap()*1.1,
        }));
    }
    println!("{}", serde_json::to_string_pretty(&output).unwrap());
    assert_eq!(output.len(), 8);
    if output
        .iter()
        .any(|v| v["parity"] != true || v["speedPass"] != true)
    {
        eprintln!("P00 parity or p95 exceeded. See the per-query report.");
        drop(store);
        root.close().unwrap();
        std::process::exit(1);
    }
}
