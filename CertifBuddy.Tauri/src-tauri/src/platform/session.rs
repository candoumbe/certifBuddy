//! `SystemEvents.SessionSwitch` / `SystemEvents.PowerModeChanged` from v1 `MainWindow.Assistant`:
//! the assistant pauses while the session is locked (or disconnected) and while the computer
//! sleeps.
//!
//! On Windows a hidden top-level window receives `WM_WTSSESSION_CHANGE` (registered with
//! `WTSRegisterSessionNotification`) and `WM_POWERBROADCAST`. Other platforms are not covered yet.

use tauri::AppHandle;

/// `SessionSwitchReason` → locked state; `None` for the reasons v1 ignores.
pub fn session_change_locks(reason: u32) -> Option<bool> {
    // WTS_CONSOLE_CONNECT 1, WTS_CONSOLE_DISCONNECT 2, WTS_REMOTE_CONNECT 3, WTS_REMOTE_DISCONNECT 4,
    // WTS_SESSION_LOGON 5, WTS_SESSION_LOCK 7, WTS_SESSION_UNLOCK 8.
    match reason {
        2 | 4 | 7 => Some(true),
        1 | 3 | 5 | 8 => Some(false),
        _ => None,
    }
}

/// `PowerModes` → suspended state; `None` for the events v1 ignores.
pub fn power_event_suspends(event: u32) -> Option<bool> {
    // PBT_APMSUSPEND 4, PBT_APMRESUMESUSPEND 7, PBT_APMRESUMEAUTOMATIC 18.
    match event {
        4 => Some(true),
        7 | 18 => Some(false),
        _ => None,
    }
}

#[cfg(not(windows))]
pub fn start(_app: AppHandle) {}

#[cfg(windows)]
pub fn start(app: AppHandle) {
    std::thread::Builder::new()
        .name("session-events".into())
        .spawn(move || windows_impl::run(app))
        .expect("the session events thread starts");
}

#[cfg(windows)]
mod windows_impl {
    use std::sync::OnceLock;

    use tauri::AppHandle;
    use windows::Win32::Foundation::{HWND, LPARAM, LRESULT, WPARAM};
    use windows::Win32::System::LibraryLoader::GetModuleHandleW;
    use windows::Win32::System::RemoteDesktop::{NOTIFY_FOR_THIS_SESSION, WTSRegisterSessionNotification};
    use windows::Win32::UI::WindowsAndMessaging::{
        CreateWindowExW, DefWindowProcW, DispatchMessageW, GetMessageW, MSG, RegisterClassW, TranslateMessage,
        WINDOW_EX_STYLE, WM_POWERBROADCAST, WM_WTSSESSION_CHANGE, WNDCLASSW, WS_OVERLAPPED,
    };
    use windows::core::w;

    use crate::app::runtime::with_controller;

    static APP: OnceLock<AppHandle> = OnceLock::new();

    extern "system" fn window_procedure(window: HWND, message: u32, wparam: WPARAM, lparam: LPARAM) -> LRESULT {
        if let Some(app) = APP.get() {
            if message == WM_WTSSESSION_CHANGE {
                if let Some(locked) = super::session_change_locks(wparam.0 as u32) {
                    with_controller(app, |controller| controller.set_system_locked(locked));
                }
            } else if message == WM_POWERBROADCAST {
                if let Some(suspended) = super::power_event_suspends(wparam.0 as u32) {
                    with_controller(app, |controller| controller.set_system_suspended(suspended));
                }
            }
        }
        unsafe { DefWindowProcW(window, message, wparam, lparam) }
    }

    pub fn run(app: AppHandle) {
        let _ = APP.set(app);
        unsafe {
            let Ok(module) = GetModuleHandleW(None) else {
                return;
            };
            let class_name = w!("CertifBuddySessionEvents");
            let class = WNDCLASSW {
                lpfnWndProc: Some(window_procedure),
                hInstance: module.into(),
                lpszClassName: class_name,
                ..Default::default()
            };
            if RegisterClassW(&class) == 0 {
                return;
            }
            // A top-level window (never shown): message-only windows do not receive the
            // WM_POWERBROADCAST broadcasts.
            let Ok(window) = CreateWindowExW(
                WINDOW_EX_STYLE::default(),
                class_name,
                w!("Certif Buddy session events"),
                WS_OVERLAPPED,
                0,
                0,
                0,
                0,
                None,
                None,
                Some(module.into()),
                None,
            ) else {
                return;
            };
            let _ = WTSRegisterSessionNotification(window, NOTIFY_FOR_THIS_SESSION);
            let mut message = MSG::default();
            while GetMessageW(&mut message, None, 0, 0).as_bool() {
                let _ = TranslateMessage(&message);
                DispatchMessageW(&message);
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn session_reasons_match_v1() {
        assert_eq!(session_change_locks(7), Some(true));
        assert_eq!(session_change_locks(4), Some(true));
        assert_eq!(session_change_locks(2), Some(true));
        assert_eq!(session_change_locks(8), Some(false));
        assert_eq!(session_change_locks(5), Some(false));
        assert_eq!(session_change_locks(1), Some(false));
        assert_eq!(session_change_locks(3), Some(false));
        assert_eq!(session_change_locks(6), None);
    }

    #[test]
    fn power_events_match_v1() {
        assert_eq!(power_event_suspends(4), Some(true));
        assert_eq!(power_event_suspends(7), Some(false));
        assert_eq!(power_event_suspends(18), Some(false));
        assert_eq!(power_event_suspends(10), None);
    }
}
