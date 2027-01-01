//! One-shot Windows privilege check. No command execution, paths or WebView input.
#[cfg(windows)]
mod session;
#[cfg(windows)]
mod windows;

#[cfg(windows)]
#[tokio::main(flavor = "current_thread")]
async fn main() -> std::process::ExitCode {
    use std::process::ExitCode;
    match session::run().await {
        Ok(()) => ExitCode::SUCCESS,
        Err(e) => {
            eprintln!("helper: {e}");
            ExitCode::from(if e.raw_os_error() == Some(1223) { 3 } else { 2 })
        }
    }
}

#[cfg(not(windows))]
fn main() {
    std::process::exit(2)
}
