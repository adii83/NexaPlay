//! Compiled only for the explicit boundary-probe build; no real file/Steam operation.
use nexaplay_profile::MigrationProfile;
use std::{
    fs,
    io::{Read, Write},
    net::TcpListener,
    time::{SystemTime, UNIX_EPOCH},
};

#[tauri::command]
pub fn fixture_file_operation() -> &'static str {
    "CANARY_REACHED"
}

#[tauri::command]
pub fn fixture_steam_operation() -> &'static str {
    "CANARY_REACHED"
}

pub fn fixture_profile() -> std::io::Result<MigrationProfile> {
    let nonce = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map_err(std::io::Error::other)?
        .as_nanos();
    let base =
        std::env::temp_dir().join(format!("nexaplay-boundary-{}-{nonce}", std::process::id()));
    let profile = MigrationProfile::new(&base)?;
    profile.initialize()?;
    let synthetic = serde_json::json!({"schemaVersion":1,"sharing":{"username":"fixture-user","password":format!("fixture-only-{}-{nonce}", std::process::id())}});
    fs::write(
        profile.config().join("secrets.json"),
        serde_json::to_vec(&synthetic)?,
    )?;
    Ok(profile)
}

use std::{
    path::PathBuf,
    sync::{
        Arc, Mutex,
        atomic::{AtomicBool, AtomicUsize, Ordering},
    },
    time::Duration,
};
use tauri::{Manager, Url};

const WEBSITE: &str = "/fixture/42/site-b/r2";
const REMOTE: &str = "remote-panel";

#[derive(Default)]
struct Visit {
    generation: u32,
    active: bool,
}

impl Visit {
    fn transition(&mut self, op: &str, generation: u32) -> Result<u32, &'static str> {
        if generation != self.generation {
            return Err("stale");
        }
        match op {
            "open" if !self.active => {
                self.generation += 1;
                self.active = true;
            }
            "close" if self.active => self.active = false,
            "read" if self.active => {}
            _ => return Err("inactive"),
        }
        Ok(self.generation)
    }
}

pub struct Panel {
    directory: PathBuf,
    visit: Mutex<Visit>,
    denied: Arc<AtomicUsize>,
}

impl Panel {
    pub fn new(profile: &MigrationProfile) -> Self {
        Self {
            directory: profile.root().join("remote-webview"),
            visit: Mutex::default(),
            denied: Arc::default(),
        }
    }
}

#[derive(serde::Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Query {
    op: String,
    generation: u32,
    app: u32,
    account: String,
    revision: u32,
}

// AppID alone cannot select a provider. Source and revision belong to the
// backend's fixed catalog, never a URL or provider supplied by the page.
fn source(query: &Query) -> Result<&'static str, &'static str> {
    match (query.app, query.account.as_str(), query.revision) {
        (42, "local-a", 1) => Ok("native"),
        (42, "site-b", 2) => Ok("website"),
        _ => Err("identity"),
    }
}

#[tauri::command]
pub async fn fixture_sharing(
    webview: tauri::Webview,
    panel: tauri::State<'_, Panel>,
    query: Query,
) -> Result<serde_json::Value, &'static str> {
    let url = webview.url().map_err(|_| "caller")?;
    crate::boundary::authorize(webview.label(), &url, false).map_err(|_| "caller")?;
    let route = source(&query)?;
    if query.op != "read" && route != "website" {
        return Err("route");
    }
    let generation = panel
        .visit
        .lock()
        .map_err(|_| "state")?
        .transition(&query.op, query.generation)?;
    let app = webview.app_handle();
    if query.op == "open" {
        if open_remote(app, &panel, generation).is_err() {
            panel.visit.lock().map_err(|_| "state")?.active = false;
            return Err("window");
        }
    } else if query.op == "close"
        && let Some(window) = app.get_webview_window(REMOTE)
    {
        window.destroy().map_err(|_| "close")?;
    }
    Ok(serde_json::json!({
        "route":route, "generation":generation, "account":query.account,
        "denied":panel.denied.load(Ordering::SeqCst)
    }))
}

fn open_remote(
    app: &tauri::AppHandle,
    panel: &Panel,
    generation: u32,
) -> Result<(), Box<dyn std::error::Error>> {
    let listener = TcpListener::bind("127.0.0.1:0")?;
    listener.set_nonblocking(true)?;
    let address = listener.local_addr()?;
    let document: Url = format!("http://{address}{WEBSITE}").parse()?;
    let denied = Arc::clone(&panel.denied);
    denied.store(0, Ordering::SeqCst);
    let stopped = Arc::new(AtomicBool::new(false));
    let done = Arc::clone(&stopped);
    let window = tauri::WebviewWindowBuilder::new(
        app,
        REMOTE,
        tauri::WebviewUrl::External(document.clone()),
    )
    .title("NexaPlay Boundary Probe - Remote")
    .inner_size(760.0, 700.0)
    .data_directory(panel.directory.clone())
    .on_navigation(move |url| {
        if *url == document {
            return true;
        }
        if url.origin() == document.origin() && url.path() == "/fixture/42/other/r2" {
            denied.fetch_or(1, Ordering::SeqCst);
        } else if url.as_str() == "http://tauri.localhost/index.html" {
            denied.fetch_or(2, Ordering::SeqCst);
        }
        false
    })
    .on_new_window(|_, _| tauri::webview::NewWindowResponse::Deny)
    .build()?;
    let handle = app.clone();
    window.on_window_event(move |event| {
        if matches!(event, tauri::WindowEvent::Destroyed) {
            done.store(true, Ordering::Release);
            if let Ok(mut visit) = handle.state::<Panel>().visit.lock()
                && visit.generation == generation
            {
                visit.active = false;
            }
        }
    });
    std::thread::spawn(move || {
        while !stopped.load(Ordering::Acquire) {
            let mut stream = match listener.accept() {
                Ok((stream, _)) => stream,
                Err(error) if error.kind() == std::io::ErrorKind::WouldBlock => {
                    std::thread::sleep(Duration::from_millis(15));
                    continue;
                }
                Err(_) => break,
            };
            let limit = Some(Duration::from_secs(2));
            let _ = stream.set_read_timeout(limit);
            let _ = stream.set_write_timeout(limit);
            let mut request = [0_u8; 8192];
            let mut size = 0;
            while size < request.len() {
                match stream.read(&mut request[size..]) {
                    Ok(0) | Err(_) => break,
                    Ok(n) => size += n,
                }
                if request[..size].windows(4).any(|w| w == b"\r\n\r\n") {
                    break;
                }
            }
            if stopped.load(Ordering::Acquire) {
                break;
            }
            let request = String::from_utf8_lossy(&request[..size]);
            let path = request
                .lines()
                .next()
                .and_then(|line| line.strip_prefix("GET "))
                .and_then(|line| line.strip_suffix(" HTTP/1.1"));
            let host = format!("Host: {address}");
            let (status, mime, body) =
                match path.filter(|_| request.lines().any(|h| h.eq_ignore_ascii_case(&host))) {
                    Some(WEBSITE) => (
                        "200 OK",
                        "text/html; charset=utf-8",
                        include_str!("../../../tools/p01/boundary/index.html"),
                    ),
                    Some("/probe.js") => (
                        "200 OK",
                        "text/javascript; charset=utf-8",
                        include_str!("../../../tools/p01/boundary/probe.js"),
                    ),
                    _ => ("404 Not Found", "text/plain", "not found"),
                };
            let _ = write!(
                stream,
                "HTTP/1.1 {status}\r\nContent-Type: {mime}\r\nCache-Control: no-store\r\nContent-Length: {}\r\nConnection: close\r\n\r\n{body}",
                body.len()
            );
        }
    });
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dispose_and_reopen_reject_late_messages() {
        let mut visit = Visit::default();
        assert_eq!(visit.transition("open", 0), Ok(1));
        assert_eq!(visit.transition("close", 1), Ok(1));
        assert_eq!(visit.transition("read", 1), Err("inactive"));
        assert_eq!(visit.transition("open", 1), Ok(2));
        assert_eq!(visit.transition("close", 1), Err("stale"));
        assert_eq!(visit.transition("read", 2), Ok(2));
    }

    #[test]
    fn account_and_revision_select_the_route() {
        let mut q = Query {
            op: "read".into(),
            generation: 1,
            app: 42,
            account: "site-b".into(),
            revision: 2,
        };
        assert_eq!(source(&q), Ok("website"));
        q.account = "local-a".into();
        assert_eq!(source(&q), Err("identity"));
        q.revision = 1;
        assert_eq!(source(&q), Ok("native"));
        q.app = 43;
        assert_eq!(source(&q), Err("identity"));
    }
}
