use nexaplay_core::feedback::failure_message;

#[test]
fn replay_feedback_actions_and_redaction() {
    let corpus = include_str!("../../../docs/ai/checkpoints/assets/2026-12-29-p05/feedback.jsonl");
    assert_eq!(corpus.lines().count(), 24);
    for line in corpus.lines() {
        let row: serde_json::Value = serde_json::from_str(line).unwrap();
        let message = failure_message(row["args"][0].as_str(), row["args"][1].as_str());
        assert_eq!(row["ok"], message);
        assert!(
            message.len() <= 85 && !message.contains("private-file") && !message.contains(".vdf")
        );
    }
}
