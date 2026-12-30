pub fn resolve_mode(configured: &str, url: &str) -> Option<&'static str> {
    match configured {
        "auto" if url.to_ascii_lowercase().contains("spin0zai") => Some("spin0zai"),
        "auto" | "standard" => Some("standard"),
        "spin0zai" => Some("spin0zai"),
        _ => None,
    }
}
