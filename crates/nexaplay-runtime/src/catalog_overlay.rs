//! Reconcile the two protection feeds and sparse overrides inside the same
//! transaction that publishes the validated source bodies.
use crate::{
    catalog::CatalogError,
    feeds::{FeedKind, ordered_ids, source},
    sources::Result,
};
use nexaplay_core::search::normalize;
use rusqlite::{Transaction, params};
use serde::Deserialize;
use serde_json::Value;
use std::collections::BTreeMap;
use tokio_util::sync::CancellationToken;

#[derive(Default, Deserialize)]
#[serde(default)]
struct Sparse {
    title: Option<String>,
    library_capsule: Option<String>,
    library_capsule_2x: Option<String>,
    genre: Option<String>,
    price_normalized: Option<i32>,
    price_display: Option<String>,
    protection: Option<bool>,
    has_denuvo: Option<bool>,
    requires_third_party: Option<bool>,
}

pub(crate) fn validate(root: &Value) -> bool {
    root.as_object().is_some_and(|map| {
        map.iter().all(|(id, row)| {
            id.parse::<i32>().is_ok_and(|id| id > 0)
                && row.is_object()
                && row.get("catalog").is_none_or(|v| {
                    v.is_object() && serde_json::from_value::<Sparse>(v.clone()).is_ok()
                })
                && row.get("detail").is_none_or(Value::is_object)
        })
    })
}

pub(crate) fn reconcile(tx: &Transaction<'_>, cancel: &CancellationToken) -> Result<Vec<i32>> {
    let mut rows = BTreeMap::<i32, Sparse>::new();
    for kind in [FeedKind::NewFix, FeedKind::FixGames] {
        if let Some(v) = source(tx, kind)? {
            for id in ordered_ids(&v) {
                rows.entry(id).or_default().protection = Some(true);
            }
        }
    }
    if let Some(overrides) = source(tx, FeedKind::Overrides)? {
        for (key, row) in overrides.as_object().ok_or(CatalogError::InvalidSchema)? {
            if let Some(catalog) = row.get("catalog") {
                let id = key.parse().map_err(|_| CatalogError::InvalidSchema)?;
                let mut value: Sparse = serde_json::from_value(catalog.clone())
                    .map_err(|_| CatalogError::InvalidSchema)?;
                value.protection = value
                    .protection
                    .or_else(|| rows.get(&id).and_then(|v| v.protection));
                rows.insert(id, value);
            }
        }
    }
    // Only touch changed IDs. Games queries join the overlay directly, including
    // normalized_name. No independent full-text index can serve an old title.
    let mut previous = tx
        .prepare("SELECT appid FROM catalog_runtime_overrides")
        .map_err(|_| CatalogError::Query)?
        .query_map([], |r| r.get::<_, i32>(0))
        .map_err(|_| CatalogError::Query)?
        .collect::<rusqlite::Result<std::collections::BTreeSet<_>>>()
        .map_err(|_| CatalogError::Query)?;
    let mut changed = Vec::new();
    let mut upsert=tx.prepare("INSERT INTO catalog_runtime_overrides
        (appid,name,normalized_name,library_capsule,genre,price_normalized,price_display,protection,tier,has_denuvo,requires_third_party)
        VALUES(?,?,?,?,?,?,?,?,NULL,?,?)
        ON CONFLICT(appid) DO UPDATE SET name=excluded.name,normalized_name=excluded.normalized_name,
        library_capsule=excluded.library_capsule,genre=excluded.genre,price_normalized=excluded.price_normalized,
        price_display=excluded.price_display,protection=excluded.protection,tier=NULL,
        has_denuvo=excluded.has_denuvo,requires_third_party=excluded.requires_third_party
        WHERE (name,normalized_name,library_capsule,genre,price_normalized,price_display,protection,tier,has_denuvo,requires_third_party)
        IS NOT (excluded.name,excluded.normalized_name,excluded.library_capsule,excluded.genre,excluded.price_normalized,
        excluded.price_display,excluded.protection,NULL,excluded.has_denuvo,excluded.requires_third_party)").map_err(|_|CatalogError::Query)?;
    for (id, row) in rows {
        if cancel.is_cancelled() {
            return Err(CatalogError::Cancelled);
        }
        previous.remove(&id);
        let normalized = row.title.as_deref().map(|name| normalize(Some(name)));
        let genre = row.genre.map(|list| {
            Value::from(
                list.split(',')
                    .map(str::trim)
                    .filter(|s| !s.is_empty())
                    .collect::<Vec<_>>(),
            )
            .to_string()
        });
        if upsert
            .execute(params![
                id,
                row.title,
                normalized,
                row.library_capsule.or(row.library_capsule_2x),
                genre,
                row.price_normalized,
                row.price_display,
                row.protection,
                row.has_denuvo,
                row.requires_third_party
            ])
            .map_err(|_| CatalogError::Query)?
            != 0
        {
            changed.push(id);
        }
    }
    for id in previous {
        tx.execute("DELETE FROM catalog_runtime_overrides WHERE appid=?", [id])
            .map_err(|_| CatalogError::Query)?;
        changed.push(id);
    }
    Ok(changed)
}

// Convert the private override vocabulary into the public R2 representation.
// Explicit empty lists clear the field. Missing fields leave the source intact.
fn detail_value(name: &str, value: &Value) -> Option<Value> {
    use serde_json::json;
    match name {
        "background_image" => Some(json!([{"url": value.as_str()?}])),
        "categories" | "developers" | "publishers" => {
            let strings = value.as_array()?.iter().filter_map(Value::as_str);
            Some(Value::Array(
                strings
                    .map(|s| {
                        if name == "categories" {
                            json!({"description":s})
                        } else {
                            Value::from(s)
                        }
                    })
                    .collect(),
            ))
        }
        "screenshots" | "movies" => {
            let rows = value
                .as_array()?
                .iter()
                .filter(|v| v.is_object())
                .enumerate();
            Some(Value::Array(rows.map(|(i, item)| {
                let id = item["id"].as_u64().filter(|id| *id > 0 && *id <= i32::MAX as u64).unwrap_or(i as u64);
                let thumbnail = item["thumbnail"].as_str().unwrap_or_default();
                if name == "screenshots" {
                    json!({"id":id, "path_thumbnail":thumbnail, "path_full":item["full"].as_str().unwrap_or_default()})
                } else {
                    json!({"id":id,"name":item["name"].as_str().unwrap_or_default(),"thumbnail":thumbnail,
                        "hls_h264":item["hls_url"].as_str(),"dash_h264":item["dash_h264_url"].as_str(),
                        "highlight":item["is_highlight"].as_bool().unwrap_or_default()})
                }
            }).collect()))
        }
        _ => value.as_str().map(Value::from),
    }
}

// Apply detail overrides on read. The on-disk R2 body stays intact so removing
// an override also works offline and does not require an extra download.
pub(crate) fn detail(mut raw: Value, overlay: &Value) -> Value {
    for (name, value) in overlay.as_object().into_iter().flatten() {
        let (section, parent, field) = match name.as_str() {
            "screenshots" | "movies" => ("assets", None, name.as_str()),
            "background_image" => ("assets", None, "background_raw"),
            "support_url" => ("store_data", Some("support_info"), "url"),
            "support_email" => ("store_data", Some("support_info"), "email"),
            "store_price_currency" => ("store_data", Some("price_overview"), "currency"),
            "store_price_final_formatted" => {
                ("store_data", Some("price_overview"), "final_formatted")
            }
            "pc_requirements_minimum"
            | "pc_requirements_recommended"
            | "mac_requirements_minimum"
            | "mac_requirements_recommended"
            | "linux_requirements_minimum"
            | "linux_requirements_recommended" => {
                let (parent, field) = name.rsplit_once('_').unwrap();
                ("store_data", Some(parent), field)
            }
            "short_description"
            | "about_the_game"
            | "detailed_description"
            | "supported_languages"
            | "website"
            | "developers"
            | "publishers"
            | "release_date"
            | "categories"
            | "legal_notice"
            | "drm_notice" => ("store_data", None, name.as_str()),
            _ => continue,
        };
        let Some(converted) = detail_value(name, value) else {
            continue;
        };
        if !raw[section].is_object() {
            raw[section] = serde_json::json!({});
        }
        let mut target = &mut raw[section];
        if let Some(parent) = parent {
            if !target[parent].is_object() {
                target[parent] = serde_json::json!({});
            }
            target = &mut target[parent];
        }
        target[field] = converted;
    }
    raw
}

#[cfg(test)]
mod tests {
    use super::detail;
    use serde_json::json;

    #[test]
    fn sparse_detail_preserves_r2_shape_and_unrelated_fields() {
        let source = json!({"store_data":{"support_info":{"email":"original"},"developers":["old"],
            "price_overview":{"currency":"IDR"},"website":"site"}});
        let overlay = json!({"support_url":"help","developers":[],"categories":["Action"],
            "store_price_final_formatted":"Free","pc_requirements_minimum":"8 GB",
            "background_image":"bg","screenshots":[{"thumbnail":"small","full":"large","id":9}],
            "movies":[{"thumbnail":"t","hls_url":"stream","dash_h264_url":"video","is_highlight":true}],
            "website":null,"price_overview":"unknown"});
        let result = detail(source, &overlay);
        let store = &result["store_data"];
        assert_eq!(store["website"], "site");
        assert_eq!(
            store["support_info"],
            json!({"email":"original","url":"help"})
        );
        assert_eq!(
            store["price_overview"],
            json!({"currency":"IDR","final_formatted":"Free"})
        );
        assert_eq!(store["developers"], json!([]));
        assert_eq!(store["categories"][0]["description"], "Action");
        assert_eq!(store["pc_requirements"]["minimum"], "8 GB");
        let assets = &result["assets"];
        assert_eq!(assets["background_raw"][0]["url"], "bg");
        assert_eq!(
            assets["screenshots"][0],
            json!({"id":9,"path_thumbnail":"small","path_full":"large"})
        );
        assert_eq!(
            assets["movies"][0],
            json!({"id":0,"name":"","thumbnail":"t","hls_h264":"stream","dash_h264":"video","highlight":true})
        );
    }
}
