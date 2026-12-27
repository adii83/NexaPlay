/// These identifiers are ASCII. OrdinalIgnoreCase does not trim or apply locale rules.
pub const BYPASS: &str = "steam-sharing";
pub const THIRD_PARTY: &str = "steam-sharing-third-party";
pub const ACCOUNT: &str = "steam-sharing-akun";

pub fn is_steam_category(id: Option<&str>) -> bool {
    id.is_some_and(|id| {
        [BYPASS, THIRD_PARTY, ACCOUNT]
            .iter()
            .any(|known| id.eq_ignore_ascii_case(known))
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn exact_ids_are_case_insensitive_but_not_trimmed() {
        for id in [BYPASS, THIRD_PARTY, ACCOUNT] {
            assert!(is_steam_category(Some(&id.to_ascii_uppercase())));
        }
        assert!(!is_steam_category(None));
        for id in [
            "",
            " steam-sharing",
            "ſteam-sharing",
            "steam-sharıng",
            "steam-sharing-🎮",
        ] {
            assert!(!is_steam_category(Some(id)));
        }
    }
}
