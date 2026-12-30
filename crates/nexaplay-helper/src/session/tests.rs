use super::*;
use std::{os::windows::io::AsHandle, process::Command};

#[tokio::test]
async fn invalid_messages() {
    assert!(name("../invalid").is_err());
    for bad in [
        Frame::Finish {},
        Frame::Hello {
            version: 2,
            challenge: [1; 32],
        },
    ] {
        let (mut server, mut client) = tokio::io::duplex(2048);
        send(&mut server, bad).await.unwrap();
        assert_eq!(
            serve(&mut client, false).await.unwrap_err().kind(),
            InvalidData
        );
    }
    let mut size = &[4, 1][..];
    assert_eq!(receive(&mut size).await.unwrap_err().kind(), InvalidData);
    assert!(serde_json::from_str::<Frame>(r#"{"kind":"Finish","command":"other"}"#).is_err());
    assert!(serde_json::from_str::<Frame>(r#"{"kind":"Run"}"#).is_err());
    let mut wrong = vec![];
    send(&mut wrong, Frame::Ready { challenge: [9; 32] })
        .await
        .unwrap();
    assert!(
        expect(&mut wrong.as_slice(), Frame::Ready { challenge: [8; 32] })
            .await
            .is_err()
    );
}

fn spawn(case: &str, id: &str) -> std::process::Child {
    Command::new(std::env::current_exe().unwrap())
        .args(["--exact", "session::tests::peer"])
        .env("NEXA_TEST_CASE", case)
        .env("NEXA_TEST_ID", id)
        .env("NEXA_TEST_PID", std::process::id().to_string())
        .env("NEXA_TEST_BIRTH", windows::birth().unwrap().to_string())
        .spawn()
        .unwrap()
}

#[tokio::test]
async fn peer() {
    let Ok(case) = std::env::var("NEXA_TEST_CASE") else {
        return;
    };
    let id = std::env::var("NEXA_TEST_ID").unwrap();
    let pid = std::env::var("NEXA_TEST_PID").unwrap();
    let birth = std::env::var("NEXA_TEST_BIRTH").unwrap();
    match case.as_str() {
        "ok" | "cancel" => child(&id, &pid, &birth, false).await.unwrap(),
        "birth" => assert_eq!(
            child(&id, &pid, "0", false).await.unwrap_err().kind(),
            io::ErrorKind::PermissionDenied
        ),
        "pid" => assert_eq!(
            child(&id, "0", &birth, false).await.unwrap_err().kind(),
            io::ErrorKind::PermissionDenied
        ),
        "disconnect" => assert!(child(&id, &pid, &birth, false).await.is_err()),
        "idle" => sleep(Duration::from_secs(10)).await,
        _ => panic!("unexpected test"),
    }
}

#[tokio::test]
async fn peer_validation_and_completion() {
    for case in ["ok", "cancel", "birth", "pid", "disconnect"] {
        let id = random().unwrap().map(|b| format!("{b:02x}")).concat();
        let mut pipe = ServerOptions::new()
            .first_pipe_instance(true)
            .reject_remote_clients(true)
            .max_instances(1)
            .create(name(&id).unwrap())
            .unwrap();
        let peer: OwnedHandle = spawn(case, &id).into();
        timeout(LIMIT, pipe.connect()).await.unwrap().unwrap();
        if matches!(case, "ok" | "cancel") {
            windows::client(&pipe, &peer).unwrap();
            let challenge = random().unwrap();
            send(
                &mut pipe,
                Frame::Hello {
                    version: VERSION,
                    challenge,
                },
            )
            .await
            .unwrap();
            expect(&mut pipe, Frame::Ready { challenge }).await.unwrap();
            send(&mut pipe, Frame::CheckElevation {}).await.unwrap();
            expect(&mut pipe, Frame::Progress { percent: 50 })
                .await
                .unwrap();
            let cancelled = case == "cancel";
            send(
                &mut pipe,
                if cancelled {
                    Frame::Cancel {}
                } else {
                    Frame::Finish {}
                },
            )
            .await
            .unwrap();
            expect(
                &mut pipe,
                Frame::Result {
                    cancelled,
                    elevated: false,
                },
            )
            .await
            .unwrap();
        } else if case == "disconnect" {
            let mut wrong = spawn("idle", &id);
            assert!(
                windows::client(&pipe, &wrong.as_handle().try_clone_to_owned().unwrap()).is_err()
            );
            wrong.kill().unwrap();
            wrong.wait().unwrap();
        }
        drop(pipe);
        timeout(LIMIT, wait_exit(&peer)).await.unwrap().unwrap();
        assert_eq!(windows::exit_code(&peer).unwrap(), 0, "{case}");
    }
}

// Keep the transport open after killing the monitored process. EOF cannot make this pass.
#[tokio::test]
async fn parent_death_with_live_transport() {
    let mut parent = spawn("idle", "unused");
    let handle = parent.as_handle().try_clone_to_owned().unwrap();
    let (_open, mut client) = tokio::io::duplex(2048);
    assert!(!windows::exited(&handle).unwrap());
    let stop = async {
        sleep(Duration::from_millis(60)).await;
        parent.kill().unwrap();
        parent.wait().unwrap();
    };
    let (result, ()) = tokio::join!(
        timeout(Duration::from_secs(2), watch(&handle, &mut client, false)),
        stop
    );
    assert_eq!(
        result.unwrap().unwrap_err().kind(),
        io::ErrorKind::ConnectionAborted
    );
}
