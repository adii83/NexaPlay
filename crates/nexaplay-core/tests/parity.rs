//! Compare the projected public results of tools/p00/Contracts/Program.cs.
//! Inputs include C# computed properties. The domain deserializes source fields only.
use nexaplay_core::{catalog::*, category, search, sharing};
use serde::de::DeserializeOwned;
use serde_json::{Value, json};
use sha2::{Digest, Sha256};
use std::{collections::BTreeSet, sync::Arc};

const CONTRACTS: &str =
    include_str!("../../../NexaPlay.SelfCheck/Fixtures/Migration/contracts-v2.jsonl");
const MANIFEST: &str =
    include_str!("../../../NexaPlay.SelfCheck/Fixtures/Migration/fixture-manifest.json");
const LEAF: &str = include_str!("../../../docs/ai/checkpoints/assets/2026-12-27-p02/cases.jsonl");

fn sha256(input: &str) -> String {
    use std::fmt::Write;
    let mut output = String::new();
    for byte in Sha256::digest(input.as_bytes()) {
        write!(output, "{byte:02x}").unwrap();
    }
    output
}

fn read<T: DeserializeOwned>(value: &Value) -> T {
    serde_json::from_value(value.clone()).unwrap()
}

fn evaluate(op: &str, a: &Value) -> Value {
    let value = match op {
        "normalize" => json!(search::normalize(a["text"].as_str())),
        "normalize-units" => match search::normalize_units(&read::<Vec<u16>>(&a["units"])) {
            Ok(text) => json!(text),
            Err(_) => {
                return json!({"errorType":"System.ArgumentException","message":"String contains invalid Unicode code points. (Parameter 'strInput')"});
            }
        },
        "category-id" => json!(category::is_steam_category(a["id"].as_str())),
        "category-match" => {
            let e: FixEntry = read(&a["entry"]);
            Value::Array(
                read::<Vec<String>>(&a["ids"])
                    .iter()
                    .map(|id| json!({"id":id,"matches":e.matches_category(id)}))
                    .collect(),
            )
        }
        "protection" => json!(protection(
            read(&a["baseValue"]),
            read(&a["member"]),
            read(&a["runtime"])
        )),
        "availability" => {
            let id = read(&a["appid"]);
            let source = Snapshot {
                fixes: read(&a["fixes"]),
                steam: read(&a["steam"]),
            };
            let (route, selected) = resolve(&source, id);
            json!({"route":format!("{route:?}"), "selected":selected.map(|e| &e.title),
                "find": find(&source.fixes,id).map(|e| &e.title),
                "matches":source.fixes.iter().map(|e| e.matches_app(id)).collect::<Vec<_>>(),
                "available":route != Route::Unavailable})
        }
        "next-step" => {
            let step = read::<Route>(&a["route"]).next_step(read(&a["denuvo"]), read(&a["adding"]));
            json!(format!("{step:?}"))
        }
        "fix-domain" => {
            let e: FixEntry = read(&a["entry"]);
            let copy = e.copy_for_listing(Some("https://example.invalid/copied".into()), true);
            let same_access = match (&e.sharing_app_access, &copy.sharing_app_access) {
                (Some(x), Some(y)) => Arc::ptr_eq(x, y),
                (None, None) => true,
                _ => false,
            };
            json!({"EffectiveTargetAppId":e.effective_target_app_id(), "IsSteamType":e.is_steam_type(),
                "IsAppIdOnly":e.is_app_id_only(), "HasPopularCover":e.has_popular_cover(),
                "HasAccountLabel":e.has_account_label(), "ShowSteamSharingBadge":e.show_steam_sharing_badge(),
                "ShowAktivasiOfflineBadge":e.aktivasi_offline,
                "copied":{"AppId":copy.app_id,"TargetAppId":copy.target_app_id,"PosterUrl":copy.poster_url,
                "IsPremium":copy.is_premium,"Title":copy.title,"SharingAppAccess":copy.sharing_app_access,
                "sameFiles":Arc::ptr_eq(&e.files,&copy.files),"sameAccess":same_access}})
        }
        "game-domain" => {
            let g: GameEntry = read(&a["game"]);
            json!({"IsPremium":g.is_premium(),"HasDenuvo":g.protection,
                "DeveloperDisplay":g.developer_display(),"PublisherDisplay":g.publisher_display(),
                "PopularCoverImageUrl":g.popular_cover(),"HasPopularCover":g.popular_cover().is_some()})
        }
        "identity" => {
            let e: FixEntry = read(&a["entry"]);
            let Some(reference) = sharing::native_reference(&e, a["entry"]["Username"].as_str())
            else {
                return json!({"errorType":"System.ArgumentException","message":"Native account reference required."});
            };
            let origins = read::<Vec<String>>(&a["origins"])
                .iter()
                .map(|value| json!({"value":value, "allowed":sharing::is_origin(value)}))
                .collect::<Vec<_>>();
            json!({"reference":reference,"origins":origins})
        }
        _ => panic!("unmapped operation {op}"),
    };
    json!({"value":value})
}

#[test]
fn frozen_p02_and_supplementary_identity() {
    assert_eq!(
        sha256(CONTRACTS),
        "c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160"
    );
    let manifest: Value = serde_json::from_str(MANIFEST).unwrap();
    let mut pending = BTreeSet::new();
    for family in manifest["families"]
        .as_array()
        .unwrap()
        .iter()
        .filter(|f| f["owner"] == "P02")
    {
        for id in read::<Vec<String>>(&family["caseIds"]) {
            assert!(pending.insert(id));
        }
    }
    assert_eq!(pending.len(), 278);
    let mut seen = BTreeSet::new();
    let mut identity = 0;
    for line in CONTRACTS.lines() {
        let case: Value = serde_json::from_str(line).unwrap();
        let id = case["Id"].as_str().unwrap();
        assert!(seen.insert(id.to_owned()));
        let op = case["Operation"].as_str().unwrap();
        if op == "identity" {
            identity += 1;
        } else if !pending.remove(id) {
            continue;
        }
        assert_eq!(
            evaluate(op, &case["Arguments"]),
            case["Expected"],
            "{id} culture {}",
            case["Culture"]
        );
    }
    assert_eq!(seen.len(), 326);
    assert!(pending.is_empty(), "{pending:?}");
    assert_eq!(identity, 4);
}

#[test]
fn recorded_leaf_matches_production() {
    assert_eq!(
        sha256(LEAF),
        "029ca4c9174aaa08a559da1333eabf20f3836fe9be06736200b5feb9416c86af"
    );
    assert_eq!(LEAF.lines().count(), 233);
    for (i, line) in LEAF.lines().enumerate() {
        let case: Value = serde_json::from_str(line).unwrap();
        assert_eq!(case["fn"], "IsSteamCategory");
        let id = &case["args"][0];
        assert!(id.is_null() || id.is_string() || *id == json!({"$undefined":true}));
        assert_eq!(
            category::is_steam_category(id.as_str()),
            case["ok"],
            "record {}",
            i + 1
        );
    }
}
