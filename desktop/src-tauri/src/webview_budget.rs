//! Give our WebView2 children a persistent resident-memory budget. This limits
//! working sets, not allocations or shared mappings. No trimming timer, changes
//! to the host, or job limits that could propagate to unrelated programs.
use crate::lifecycle::{Event, Lifecycle};
use std::{
    os::windows::io::{AsRawHandle, FromRawHandle, OwnedHandle},
    sync::{
        Arc,
        mpsc::{self, SyncSender},
    },
    thread,
    time::{Duration, Instant},
};
use webview2_com::{
    Microsoft::Web::WebView2::Win32::ICoreWebView2Environment8, ProcessInfosChangedEventHandler,
};
use windows_core::Interface;
use windows_sys::Win32::{
    Foundation::{FILETIME, HANDLE, INVALID_HANDLE_VALUE},
    System::{
        Diagnostics::ToolHelp::{
            CreateToolhelp32Snapshot, PROCESSENTRY32W, Process32FirstW, Process32NextW,
            TH32CS_SNAPPROCESS,
        },
        Memory::{
            GetProcessWorkingSetSizeEx, QUOTA_LIMITS_HARDWS_MAX_ENABLE, SetProcessWorkingSetSizeEx,
        },
        SystemInformation::GetSystemTimePreciseAsFileTime,
        Threading::{
            GetCurrentProcess, GetProcessTimes, OpenProcess, PROCESS_QUERY_LIMITED_INFORMATION,
            PROCESS_SET_QUOTA,
        },
    },
};

const MAX_RESIDENT: usize = 40 * 1024 * 1024;
const WEBVIEW: &[u8] = b"msedgewebview2.exe";

fn is_webview(name: &[u16]) -> bool {
    name.get(WEBVIEW.len()) == Some(&0)
        && name
            .iter()
            .zip(WEBVIEW)
            .all(|(&unit, &byte)| u8::try_from(unit).is_ok_and(|ch| ch.eq_ignore_ascii_case(&byte)))
}

fn ticks(t: FILETIME) -> u64 {
    (u64::from(t.dwHighDateTime) << 32) | u64::from(t.dwLowDateTime)
}

fn created(handle: HANDLE) -> Option<u64> {
    let [mut start, mut exit, mut kernel, mut user] = [FILETIME::default(); 4];
    // SAFETY: a live process handle and four distinct writable FILETIMEs.
    unsafe {
        (GetProcessTimes(handle, &mut start, &mut exit, &mut kernel, &mut user) != 0)
            .then(|| ticks(start))
    }
}

struct Child {
    pid: u32,
    parent: u32,
    handle: OwnedHandle,
    birth: u64,
}

fn in_lineage(parent: u32, birth: u64, root: u32, root_birth: u64, cutoff: u64) -> bool {
    parent == root && (root_birth..=cutoff).contains(&birth)
}

fn children() -> Vec<Child> {
    let mut entries = Vec::new();
    let mut time = FILETIME::default();
    // SAFETY: each successful snapshot or OpenProcess call transfers one
    // owned handle. Keep it open through validation and quota application.
    unsafe {
        GetSystemTimePreciseAsFileTime(&mut time);
        let cutoff = ticks(time);
        let Some(host_birth) = created(GetCurrentProcess()) else {
            return entries;
        };
        let snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if snapshot == INVALID_HANDLE_VALUE {
            return entries;
        }
        let snapshot = OwnedHandle::from_raw_handle(snapshot);
        let mut item = PROCESSENTRY32W {
            dwSize: size_of::<PROCESSENTRY32W>() as u32,
            ..Default::default()
        };
        let mut candidates = Vec::new();
        let mut more = Process32FirstW(snapshot.as_raw_handle(), &mut item);
        while more != 0 {
            if is_webview(&item.szExeFile) {
                candidates.push((item.th32ProcessID, item.th32ParentProcessID));
            }
            more = Process32NextW(snapshot.as_raw_handle(), &mut item);
        }
        // Only open direct WebView2 children and their own WebView2 children.
        // Reject stale parent IDs and processes born after the snapshot began.
        let host = std::process::id();
        for direct in [true, false] {
            for &(pid, parent) in &candidates {
                if direct != (parent == host) {
                    continue;
                }
                let root = if direct {
                    Some((host, host_birth))
                } else {
                    entries
                        .iter()
                        .find(|p: &&Child| p.parent == host && p.pid == parent)
                        .map(|p| (p.pid, p.birth))
                };
                let Some((root_pid, root_birth)) = root else {
                    continue;
                };
                let handle = OpenProcess(
                    PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SET_QUOTA,
                    0,
                    pid,
                );
                if handle.is_null() {
                    continue;
                }
                let handle = OwnedHandle::from_raw_handle(handle);
                if let Some(birth) = created(handle.as_raw_handle())
                    && in_lineage(parent, birth, root_pid, root_birth, cutoff)
                {
                    entries.push(Child {
                        pid,
                        parent,
                        handle,
                        birth,
                    });
                }
            }
        }
    }
    entries
}

fn limits(process: &OwnedHandle) -> Option<(usize, usize, bool)> {
    let (mut min, mut max, mut flags) = (0, 0, 0);
    // SAFETY: process remains open and outputs are initialized locals.
    unsafe {
        (GetProcessWorkingSetSizeEx(process.as_raw_handle(), &mut min, &mut max, &mut flags) != 0)
            .then_some((min, max, flags & QUOTA_LIMITS_HARDWS_MAX_ENABLE != 0))
    }
}

fn apply(process: &OwnedHandle) -> bool {
    let Some((min, max, hard)) = limits(process) else {
        return false;
    };
    if hard && max <= MAX_RESIDENT {
        return true;
    }
    if min == 0 || min >= MAX_RESIDENT {
        return false;
    }
    // SAFETY: PROCESS_SET_QUOTA on a validated child. Preserve the existing
    // minimum. A denied request must not prevent the user from opening Games.
    unsafe {
        SetProcessWorkingSetSizeEx(
            process.as_raw_handle(),
            min,
            MAX_RESIDENT,
            QUOTA_LIMITS_HARDWS_MAX_ENABLE,
        ) != 0
            && matches!(limits(process), Some((_, MAX_RESIDENT, true)))
    }
}

pub fn start(log: Arc<Lifecycle>) -> Option<SyncSender<()>> {
    #[cfg(feature = "lifecycle-probe")]
    if crate::lifecycle_probe::active()
        && std::env::var("NEXAPLAY_PROBE_MEMORY").as_deref() == Ok("unbounded")
    {
        return None;
    }
    let (tx, rx) = mpsc::sync_channel(1);
    thread::Builder::new()
        .name("webview-budget".into())
        .spawn(move || {
            // No environment events exist during controller creation. Bound that
            // initial discovery, then sleep until WebView2 reports process changes.
            let deadline = Instant::now() + Duration::from_secs(3);
            let mut starting = true;
            let mut previous = None;
            loop {
                if starting && Instant::now() < deadline {
                    match rx.recv_timeout(Duration::from_millis(25)) {
                        Ok(()) => starting = false,
                        Err(mpsc::RecvTimeoutError::Timeout) => (),
                        Err(mpsc::RecvTimeoutError::Disconnected) => break,
                    }
                } else if rx.recv().is_err() {
                    break;
                }
                let processes = children();
                let confirmed = processes.iter().filter(|p| apply(&p.handle)).count() as u32;
                let failed = processes.len() as u32 - confirmed;
                if !starting && previous != Some((confirmed, failed)) {
                    log.record(Event::WebviewBudget { confirmed, failed });
                    previous = Some((confirmed, failed));
                }
            }
        })
        .ok()?;
    Some(tx)
}

pub fn observe(window: &tauri::WebviewWindow, signal: Option<SyncSender<()>>) {
    let Some(signal) = signal else { return };
    let _ = window.with_webview(move |view| {
        if let Ok(env) = view.environment().cast::<ICoreWebView2Environment8>() {
            let changes = signal.clone();
            let handler = ProcessInfosChangedEventHandler::create(Box::new(move |_, _| {
                let _ = changes.try_send(());
                Ok(())
            }));
            let mut token = 0;
            // SAFETY: on the UI thread. The environment owns the callback,
            // which retains only a sender, never the environment or window.
            let _ = unsafe { env.add_ProcessInfosChanged(&handler, &mut token) };
        }
        let _ = signal.try_send(());
    });
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn matches_only_the_exact_webview_image() {
        for (name, valid) in [
            ("MsEdgeWebView2.exe", true),
            ("msedge.exe", false),
            ("msedgewebview2.exe.bak", false),
            ("msedgewebview2.ťxe", false),
        ] {
            let wide = name.encode_utf16().chain([0]).collect::<Vec<_>>();
            assert_eq!(is_webview(&wide), valid);
        }
    }

    #[test]
    fn rejects_unrelated_older_and_recycled_processes() {
        assert!(in_lineage(10, 21, 10, 20, 30));
        assert!(!in_lineage(11, 21, 10, 20, 30));
        assert!(!in_lineage(10, 19, 10, 20, 30));
        assert!(!in_lineage(10, 31, 10, 20, 30));
    }
}
