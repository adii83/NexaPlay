use nexaplay_core::{catalog::*, search, sharing::*};
use std::cell::Cell;
use uuid::Uuid;

#[test]
fn cards_with_swapped_ids_cannot_be_confused() {
    struct Fake(Cell<usize>);
    impl AccountDetails for Fake {
        type Output = Uuid;
        fn details(&self, pinned: &Selection) -> Uuid {
            self.0.set(self.0.get() + 1);
            pinned.account_id
        }
    }
    let scenarios: serde_json::Value = serde_json::from_str(include_str!(
        "../../../NexaPlay.SelfCheck/Fixtures/Migration/scenarios-v1.json"
    ))
    .unwrap();
    let a = &scenarios["accountIdentity"];
    let card = |i: usize| Selection {
        app_id: serde_json::from_value(a["appId"].clone()).unwrap(),
        access_id: a["accessIds"][i].as_str().unwrap().parse().unwrap(),
        account_id: a["accountIds"][i].as_str().unwrap().parse().unwrap(),
        revision: 2,
        method: Method::Native,
    };
    let current = card(0);
    let other = card(1);
    let provider = Fake(Cell::new(0));
    for wrong in [
        Selection {
            app_id: 100,
            ..current.clone()
        },
        Selection {
            method: Method::Website,
            ..current.clone()
        },
        Selection {
            revision: 1,
            ..current.clone()
        },
        Selection {
            access_id: other.access_id,
            ..current.clone()
        },
        Selection {
            account_id: other.account_id,
            ..current.clone()
        },
        other.clone(),
    ] {
        assert!(selected_details(&provider, &current, &wrong).is_none());
    }
    assert_eq!(provider.0.get(), 0);
    for pinned in [current, other] {
        assert_eq!(
            selected_details(&provider, &pinned, &pinned),
            Some(pinned.account_id)
        );
    }
    assert_eq!(provider.0.get(), 2);
}

#[test]
fn signed_boundaries_unknown_values_and_duplicate_selection() {
    assert!(serde_json::from_str::<FixEntry>(r#"{"Category":9}"#).is_err());
    assert!(serde_json::from_str::<GameEntry>(r#"{"AppId":2147483648}"#).is_err());
    let mut e = FixEntry {
        app_id: i32::MAX,
        target_app_id: Some(i32::MIN),
        category: GameCategory::SteamAccount,
        ..Default::default()
    };
    assert_eq!(e.effective_target_app_id(), i32::MIN);
    assert!(!e.matches_app(i32::MIN));
    e.sharing_app_access = native_reference(&e, Some("first")).map(Into::into);
    let mut second = e.clone();
    second.sharing_app_access = native_reference(&second, Some("second")).map(Into::into);
    let source = Snapshot {
        steam: vec![e, second],
        ..Default::default()
    };
    let (_, selected) = resolve(&source, i32::MAX);
    assert!(std::ptr::eq(selected.unwrap(), &source.steam[0]));
    assert_eq!(search::normalize_units(&[0xd801, 0xdc00]).unwrap(), "𐐨");
    for url in [
        "http://sharing.nexaplay.local",
        "https://sharing.nexaplay.local/?q",
        "https://sharing.nexaplay.local/#x",
    ] {
        assert!(!is_origin(url));
    }
    assert!(is_origin("https://SHARING.nexaplay.local:443/"));
}
