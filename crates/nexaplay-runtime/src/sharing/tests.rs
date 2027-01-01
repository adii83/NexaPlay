use super::*;

const A: &str = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa";
const B: &str = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const C: &str = "cccccccc-cccc-cccc-cccc-cccccccccccc";

#[test]
fn strict_index_keeps_variants_and_accepts_authoritative_empty() {
    let card =
        json!({"appid":20,"access_id":A,"account_id":B,"category":"regular","password":"redacted"});
    let other = json!({"appid":20,"access_id":A,"account_id":C,"category":"third-party"});
    let v = cards(json!({"api_version":1,"cards":[card,card,other]})).unwrap();
    assert_eq!(v.as_array().unwrap().len(), 2);
    assert!(!v.to_string().contains("redacted"));
    assert_eq!(
        cards(json!({"api_version":1,"cards":[]})).unwrap(),
        json!([])
    );
    for invalid in [
        json!({"api_version":2,"cards":[]}),
        json!([{"appid":1,"access_id":"bad","account_id":null}]),
        json!([{"appid":1,"access_id":A,"account_id":B,"category":"other"}]),
        json!([0]),
        json!(["10"]),
    ] {
        assert!(cards(invalid).is_err())
    }
}
#[test]
fn pinned_primary_and_linked_preserve_identity_across_capabilities() {
    let source = Source::website(&json!({"access_id":A,"account_id":B})).unwrap();
    let mut data = json!({"api_version":1,"appid":20,"accesses":[{"access_id":A,"accounts":[
 {"account_id":A,"revision":3,"platform":"steam"},
 {"account_id":C,"revision":8,"platform":"ea"},
 {"account_id":B,"revision":7,"platform":"steam","code":{"available":true},"password":"redacted"}]}]});
    let accounts = source.accounts(20, &data).unwrap();
    assert_eq!(accounts.len(), 2);
    assert_eq!(accounts[0].pin.account_id, B);
    assert_eq!(accounts[1].pin.account_id, C);
    assert!(!json!(accounts).to_string().contains("redacted"));
    for (code, status) in [
        (json!({"available":false}), "unavailable"),
        (json!({"required":false}), "not_required"),
        (json!({"expired":true}), "expired"),
    ] {
        data["accesses"][0]["accounts"][2]["code"] = code;
        let updated = source.accounts(20, &data).unwrap();
        assert_eq!(accounts[0].pin, updated[0].pin);
        assert_eq!(updated[0].status, status)
    }
    data["accesses"][0]["accounts"][2]["revision"] = json!(9);
    assert_ne!(accounts[0].pin, source.accounts(20, &data).unwrap()[0].pin);
    data["accesses"][0]["accounts"]
        .as_array_mut()
        .unwrap()
        .pop();
    assert!(source.accounts(20, &data).is_err());
    assert!(source.accounts(21, &data).is_err());
}
fn profile() -> tempfile::TempDir {
    let tmp = tempfile::tempdir().unwrap();
    std::fs::create_dir(tmp.path().join("data")).unwrap();
    tmp
}
#[test]
fn notice_48h_restart_clock_rollback_and_reset() {
    let tmp = profile();
    let read = |t| notice(tmp.path(), false, t).unwrap();
    assert!(read(10));
    assert!(!notice(tmp.path(), true, 10).unwrap());
    assert!(!read(10));
    assert!(!read(9 + REMINDER));
    assert!(read(10 + REMINDER));
    assert!(read(9));
    reset_notice(tmp.path()).unwrap();
    assert!(read(11));
}
#[test]
fn persistent_quota_wib_midnight_retry_and_separate_accounts() {
    let tmp = profile();
    let submit = |key: &str, i: u128, t| {
        save_report(
            tmp.path(),
            key,
            &Report {
                request_id: Uuid::from_u128(i).to_string(),
                reason: "other".into(),
                note: "".into(),
            },
            t,
        )
        .unwrap()
    };
    assert_eq!(submit("a", 1, 60300)["status"], "saved");
    assert_eq!(submit("a", 1, 60301)["status"], "saved");
    assert_eq!(submit("a", 2, 60599)["retryAfterSeconds"], 1);
    assert_eq!(submit("b", 3, 60599)["status"], "saved");
    assert_eq!(submit("a", 2, 60600)["status"], "saved");
    assert_eq!(submit("a", 4, 60900)["status"], "saved");
    assert_eq!(submit("a", 5, 61199)["retryAfterSeconds"], 1);
    assert_eq!(submit("a", 5, 61200)["status"], "saved");
    assert_eq!(submit("c", 6, 61199)["status"], "saved");
    assert_eq!(submit("c", 7, 61200)["retryAfterSeconds"], 299);
    assert_eq!(submit("c", 7, 61499)["status"], "saved");
}
#[test]
fn fixture_has_exact_loopback_boundary() {
    for url in [
        "http://localhost:8080/",
        "https://127.0.0.1:1234/",
        "http://user@127.0.0.1:8080/",
        "http://127.0.0.1.evil.invalid:2222/",
    ] {
        assert!(Website::new(true, &url.parse().unwrap(), None).is_err())
    }
}
