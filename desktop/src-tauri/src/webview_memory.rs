//! Windows sends WM_SIZE with a zero client area when the window is minimized.
//! Lower the WebView2 target only then. A background window can still be visible.
use crate::lifecycle::{Event, Lifecycle};
use std::sync::{
    Arc,
    atomic::{AtomicBool, Ordering},
};
use tauri::{Manager, WebviewWindow, WindowEvent};

#[derive(Default)]
struct MinimizeState(AtomicBool);

impl MinimizeState {
    fn transition(&self, width: u32, height: u32) -> Option<bool> {
        let minimized = width == 0 && height == 0;
        (self.0.swap(minimized, Ordering::Relaxed) != minimized).then_some(minimized)
    }
}

pub fn install(window: &WebviewWindow, log: &Arc<Lifecycle>) {
    #[cfg(feature = "lifecycle-probe")]
    if crate::lifecycle_probe::active() {
        match std::env::var("NEXAPLAY_PROBE_MEMORY").as_deref() {
            Ok("control") => return,
            Ok("low") => return set_target(window, true, Arc::clone(log)),
            _ => (),
        }
    }
    let app = window.app_handle().clone();
    let log = Arc::clone(log);
    let state = MinimizeState::default();
    window.on_window_event(move |event| {
        if let WindowEvent::Resized(size) = event
            && let Some(low) = state.transition(size.width, size.height)
            && let Some(main) = app.get_webview_window("main")
        {
            set_target(&main, low, Arc::clone(&log));
        }
    });
}

// Older runtimes may not implement ICoreWebView2_19. The hint is optional,
// so a missing interface must never prevent startup or restoring the window.
fn set_target(window: &WebviewWindow, low: bool, log: Arc<Lifecycle>) {
    use webview2_com::Microsoft::Web::WebView2::Win32::{
        COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_LOW as LOW,
        COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_NORMAL as NORMAL, ICoreWebView2_19,
    };
    use windows_core::Interface;
    let _ = window.with_webview(move |view| {
        let requested = if low { LOW } else { NORMAL };
        let mut actual = if low { NORMAL } else { LOW };
        // SAFETY: Tauri runs this callback on the owning UI thread. The controller
        // stays alive during the call and the getter writes to a local enum.
        let result = unsafe {
            view.controller()
                .CoreWebView2()
                .and_then(|core| core.cast::<ICoreWebView2_19>())
                .and_then(|core| {
                    core.SetMemoryUsageTargetLevel(requested)?;
                    core.MemoryUsageTargetLevel(&mut actual)
                })
        };
        log.record(Event::MemoryTarget {
            low,
            confirmed: result.is_ok() && actual == requested,
        });
    });
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn normal_resizes_do_not_change_target_and_restore_resets_once() {
        let state = MinimizeState::default();
        assert_eq!(state.transition(1100, 740), None);
        assert_eq!(state.transition(800, 560), None);
        assert_eq!(state.transition(0, 560), None);
        for _ in 0..3 {
            assert_eq!(state.transition(0, 0), Some(true));
            assert_eq!(state.transition(0, 0), None);
            assert_eq!(state.transition(800, 560), Some(false));
            assert_eq!(state.transition(1100, 740), None);
        }
    }
}
