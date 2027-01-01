use super::*;
use url::Url;

fn allowed(s: &str) -> Option<String> {
    let url = Url::parse(s).ok()?;
    (url.scheme() == "https"
        && url.port().is_none()
        && url.username().is_empty()
        && url.password().is_none()
        && matches!(
            url.host_str(),
            Some(
                "shared.steamstatic.com"
                    | "cdn.akamai.steamstatic.com"
                    | "video.akamai.steamstatic.com"
                    | "video.fastly.steamstatic.com"
                    | "shared.fastly.steamstatic.com"
                    | "shared.akamai.steamstatic.com"
            )
        ))
    .then(|| url.into())
}
pub(super) fn image(s: &str) -> Option<String> {
    if s == "/logo.png" {
        return Some(s.to_owned());
    }
    allowed(s)
}
pub(super) fn art(v: &Value) -> Option<String> {
    if let Some(items) = v.as_array() {
        return items.iter().find_map(|item| image(item["url"].as_str()?));
    }
    image(v.as_str()?)
}

// Enrich only the twelve recent cards, from small local files after first render.
// A missing hero must never trigger a full detail fetch for each card.
pub(super) fn cached_hero(root: &Path, id: i32) -> Option<String> {
    let path = root.join("cache/details").join(format!("{id}.json"));
    let meta = fs::symlink_metadata(&path).ok()?;
    if !meta.is_file() || meta.len() > 1 << 20 {
        return None;
    }
    let raw: Value = serde_json::from_slice(&fs::read(path).ok()?).ok()?;
    art(&raw["assets"]["library_hero_2x"])
}
fn text(v: &Value) -> String {
    v.as_str().unwrap_or_default().chars().take(4096).collect()
}
fn names(v: &Value) -> Vec<String> {
    v.as_array()
        .into_iter()
        .flatten()
        .take(20)
        .map(|v| text(v.get("description").unwrap_or(v)))
        .filter(|s| !s.is_empty())
        .collect()
}

/// Explicit allowlist. Never return raw HTML, account data or arbitrary links.
pub fn rich(raw: Value) -> Value {
    let store = &raw["store_data"];
    let assets = &raw["assets"];
    let screenshots = assets["screenshots"]
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(|row| {
            let full = art(&row["path_full"]).or_else(|| art(&row["path_thumbnail"]))?;
            Some(json!({"full":full,"thumb":art(&row["path_thumbnail"]).unwrap_or(full)}))
        })
        .take(24)
        .collect::<Vec<_>>();
    let movies = assets["movies"]
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(|row| {
            let src = [
                &row["mp4"]["max"],
                &row["mp4"]["480"],
                &row["webm"]["max"],
                &row["webm"]["480"],
                &row["hls_h264"],
                &row["dash_h264"],
            ]
            .into_iter()
            .find_map(|v| allowed(v.as_str()?))?;
            Some(json!({"src":src,"name":text(&row["name"]),"poster":art(&row["thumbnail"])}))
        })
        .take(8)
        .collect::<Vec<_>>();
    let hero = [
        "library_hero_2x",
        "library_hero",
        "background_raw",
        "background",
        "header_image",
    ]
    .iter()
    .find_map(|k| art(&assets[*k]));
    json!({"description":text(&store["short_description"]),"developers":names(&store["developers"]),
        "publishers":names(&store["publishers"]),"categories":names(&store["categories"]),
        "release":text(store["release_date"].get("date").unwrap_or(&store["release_date"])),
        "hero":hero,"screenshots":screenshots,"movies":movies})
}

fn video(node: &Value) -> Option<Value> {
    let raw = ["videoId", "youtubeId", "url", "watchUrl", "embedUrl"]
        .iter()
        .find_map(|k| node[*k].as_str())?
        .trim();
    let url = Url::parse(raw).ok();
    let id = if let Some(url) = url {
        match url.host_str()? {
            "youtu.be" => url.path().trim_matches('/').to_owned(),
            "youtube.com" | "www.youtube.com" | "m.youtube.com" | "www.youtube-nocookie.com" => url
                .query_pairs()
                .find(|(k, _)| k == "v")
                .map(|(_, v)| v.into_owned())
                .or_else(|| {
                    url.path()
                        .strip_prefix("/embed/")
                        .or_else(|| url.path().strip_prefix("/shorts/"))
                        .map(String::from)
                })?,
            _ => return None,
        }
    } else {
        raw.to_owned()
    };
    if id.len() != 11
        || !id
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || b == b'-' || b == b'_')
    {
        return None;
    }
    Some(
        json!({"id":id,"title":node["title"].as_str().unwrap_or("Tutorial Video").chars().take(160).collect::<String>()}),
    )
}
fn choose(catalog: &Value, id: i32, category: &str) -> Value {
    let by_category = catalog["byCategory"].as_object().and_then(|items| {
        items
            .iter()
            .find(|(k, _)| k.trim().eq_ignore_ascii_case(category))
            .map(|(_, v)| v)
    });
    video(&catalog["byAppId"][id.to_string()])
        .or_else(|| by_category.and_then(video))
        .or_else(|| video(&catalog["default"]))
        .or_else(|| video(catalog))
        .unwrap_or_else(|| json!({"title":"Tutorial Video","id":"lkETeFanN7c"}))
}
pub(super) fn tutorial(root: &Path, id: i32, category: &str) -> Value {
    let file = root.join("config/tutorials.json");
    let data = fs::symlink_metadata(&file)
        .ok()
        .filter(|m| m.is_file() && m.len() <= 1 << 20)
        .and_then(|_| fs::read(file).ok())
        .and_then(|b| serde_json::from_slice(&b).ok())
        .unwrap_or(Value::Null);
    choose(&data, id, category)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn tutorial_precedence_and_safe_id() {
        let v = json!({"byAppId":{"10":{"url":"https://youtu.be/a1234567890"},"11":{"videoId":"bad/../path"}},
            "byCategory":{"Steam-Sharing":{"youtubeId":"c1234567890"}},"default":{"videoId":"d1234567890"}});
        assert_eq!(choose(&v, 10, "steam-sharing")["id"], "a1234567890");
        assert_eq!(choose(&v, 11, "steam-sharing")["id"], "c1234567890");
        assert_eq!(choose(&v, 11, "steam-account")["id"], "d1234567890");
        assert_eq!(
            choose(&Value::Null, 1, "steam-account")["id"],
            "lkETeFanN7c"
        );
    }
    #[test]
    fn r2_hero_prefers_first_usable_asset() {
        let raw =
            json!({"assets":{"library_hero_2x":[{"url":"file:///invalid"},{"url":"/logo.png"}]}});
        assert_eq!(rich(raw)["hero"], "/logo.png");
    }
    #[test]
    fn excludes_untrusted_media() {
        let v = rich(
            json!({"assets":{"background_raw":"file:///x","movies":[{"hls_h264":"https://user@shared.steamstatic.com/abc"}],"screenshots":[{"path_full":"https://invalid/abc"}]}}),
        );
        assert!(v["hero"].is_null());
        assert_eq!(v["movies"], json!([]));
        assert_eq!(v["screenshots"], json!([]));
    }
}
