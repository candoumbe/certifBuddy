//! `TeamsMeetingDetector` + `MainWindow.Teams`: every 3 seconds, while "pause during Teams
//! meetings" is on, looks through the Teams windows (UI Automation) for an enabled
//! "Leave" / "Hang up" button. A detection failure keeps the last known state and shows the
//! "detection unavailable" notice; detection retries on the next tick.
//!
//! Teams detection only exists on Windows, like in v1: elsewhere no meeting is ever detected.

use std::sync::{Condvar, Mutex};
use std::time::Duration;

use tauri::{AppHandle, Manager};

use crate::app::runtime::{AppState, with_controller};

const INTERVAL: Duration = Duration::from_secs(3);

/// `TeamsMeetingDetector.IsLeaveButton`.
pub fn is_leave_button(automation_id: &str, name: &str) -> bool {
    if automation_id.eq_ignore_ascii_case("hangup-button") {
        return true;
    }
    let name = name.to_lowercase();
    ["Leave", "Leave meeting", "Hang up", "Quitter", "Quitter la réunion", "Raccrocher"]
        .iter()
        .map(|label| label.to_lowercase())
        .any(|label| name == label || name.starts_with(&format!("{label} (")))
}

static WAKE: (Mutex<bool>, Condvar) = (Mutex::new(false), Condvar::new());

/// Runs a detection now instead of waiting for the next tick (option just turned on).
pub fn request_refresh() {
    let (requested, condvar) = &WAKE;
    *requested.lock().unwrap_or_else(|poisoned| poisoned.into_inner()) = true;
    condvar.notify_all();
}

fn wait_next_tick() {
    let (requested, condvar) = &WAKE;
    let guard = requested.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
    let (mut guard, _) = condvar
        .wait_timeout_while(guard, INTERVAL, |requested| !*requested)
        .unwrap_or_else(|poisoned| poisoned.into_inner());
    *guard = false;
}

fn pause_enabled(app: &AppHandle) -> bool {
    app.state::<AppState>()
        .controller
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .settings
        .pause_during_teams_meetings
}

/// `RefreshTeamsMeetingAsync`: one detection, applied to the controller.
fn refresh(app: &AppHandle, detector: &mut Detector) {
    if !pause_enabled(app) {
        return;
    }
    let result = detector.is_meeting_active();
    with_controller(app, |controller| {
        if !controller.settings.pause_during_teams_meetings {
            return;
        }
        match result {
            Ok(active) => controller.set_teams_meeting(active, false),
            // The last known state is kept.
            Err(_) => controller.set_teams_meeting(controller.teams_meeting_active, true),
        }
    });
}

/// Starts the detection thread. The first detection happens before the companion is shown
/// (`StartCompanionAsync`), so that it does not appear during a meeting.
pub fn start(app: AppHandle) {
    std::thread::Builder::new()
        .name("teams-detection".into())
        .spawn(move || {
            let mut detector = Detector::new();
            refresh(&app, &mut detector);
            with_controller(&app, |controller| controller.companion_started = true);
            loop {
                wait_next_tick();
                refresh(&app, &mut detector);
            }
        })
        .expect("the Teams detection thread starts");
}

#[cfg(not(windows))]
struct Detector;

#[cfg(not(windows))]
impl Detector {
    fn new() -> Self {
        Self
    }

    fn is_meeting_active(&mut self) -> Result<bool, String> {
        Ok(false)
    }
}

#[cfg(windows)]
struct Detector {
    automation: Option<windows::Win32::UI::Accessibility::IUIAutomation>,
}

#[cfg(windows)]
impl Detector {
    fn new() -> Self {
        use windows::Win32::System::Com::{COINIT_MULTITHREADED, CoInitializeEx};
        // The detection thread lives as long as the application: COM stays initialized.
        let _ = unsafe { CoInitializeEx(None, COINIT_MULTITHREADED) };
        Self { automation: None }
    }

    fn automation(&mut self) -> windows::core::Result<windows::Win32::UI::Accessibility::IUIAutomation> {
        use windows::Win32::System::Com::{CLSCTX_INPROC_SERVER, CoCreateInstance};
        use windows::Win32::UI::Accessibility::CUIAutomation;
        if let Some(automation) = &self.automation {
            return Ok(automation.clone());
        }
        let automation: windows::Win32::UI::Accessibility::IUIAutomation =
            unsafe { CoCreateInstance(&CUIAutomation, None, CLSCTX_INPROC_SERVER) }?;
        self.automation = Some(automation.clone());
        Ok(automation)
    }

    fn is_meeting_active(&mut self) -> Result<bool, String> {
        let process_ids = teams_process_ids().map_err(|error| error.message())?;
        if process_ids.is_empty() {
            return Ok(false);
        }
        let automation = self.automation().map_err(|error| error.message())?;
        let result = find_leave_button(&automation, &process_ids);
        if result.is_err() {
            // A broken automation client is recreated on the next attempt.
            self.automation = None;
        }
        result.map_err(|error| error.message())
    }
}

/// `Process.GetProcessesByName` for `ms-teams`, `msteams` and `Teams`.
#[cfg(windows)]
fn teams_process_ids() -> windows::core::Result<Vec<u32>> {
    use windows::Win32::Foundation::CloseHandle;
    use windows::Win32::System::Diagnostics::ToolHelp::{
        CreateToolhelp32Snapshot, PROCESSENTRY32W, Process32FirstW, Process32NextW, TH32CS_SNAPPROCESS,
    };
    const NAMES: [&str; 3] = ["ms-teams.exe", "msteams.exe", "teams.exe"];
    let mut ids = Vec::new();
    unsafe {
        let snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)?;
        let mut entry = PROCESSENTRY32W { dwSize: size_of::<PROCESSENTRY32W>() as u32, ..Default::default() };
        let mut next = Process32FirstW(snapshot, &mut entry);
        while next.is_ok() {
            let length = entry.szExeFile.iter().position(|unit| *unit == 0).unwrap_or(entry.szExeFile.len());
            let name = String::from_utf16_lossy(&entry.szExeFile[..length]).to_lowercase();
            if NAMES.contains(&name.as_str()) {
                ids.push(entry.th32ProcessID);
            }
            next = Process32NextW(snapshot, &mut entry);
        }
        let _ = CloseHandle(snapshot);
    }
    Ok(ids)
}

#[cfg(windows)]
fn find_leave_button(
    automation: &windows::Win32::UI::Accessibility::IUIAutomation,
    process_ids: &[u32],
) -> windows::core::Result<bool> {
    use windows::Win32::System::Variant::VARIANT;
    use windows::Win32::UI::Accessibility::{
        TreeScope_Children, TreeScope_Descendants, UIA_AutomationIdPropertyId, UIA_ButtonControlTypeId,
        UIA_ControlTypePropertyId, UIA_IsEnabledPropertyId, UIA_NamePropertyId, UIA_ProcessIdPropertyId,
    };
    unsafe {
        let mut condition = None;
        for id in process_ids {
            let next = automation.CreatePropertyCondition(UIA_ProcessIdPropertyId, &VARIANT::from(*id as i32))?;
            condition = Some(match condition {
                None => next,
                Some(previous) => automation.CreateOrCondition(&previous, &next)?,
            });
        }
        let Some(condition) = condition else {
            return Ok(false);
        };
        let windows = automation.GetRootElement()?.FindAll(TreeScope_Children, &condition)?;
        let buttons_condition = automation.CreateAndCondition(
            &automation.CreatePropertyCondition(UIA_ControlTypePropertyId, &VARIANT::from(UIA_ButtonControlTypeId.0))?,
            &automation.CreatePropertyCondition(UIA_IsEnabledPropertyId, &VARIANT::from(true))?,
        )?;
        let cache = automation.CreateCacheRequest()?;
        cache.AddProperty(UIA_NamePropertyId)?;
        cache.AddProperty(UIA_AutomationIdPropertyId)?;
        for index in 0..windows.Length()? {
            let window = windows.GetElement(index)?;
            let buttons = window.FindAllBuildCache(TreeScope_Descendants, &buttons_condition, &cache)?;
            for button_index in 0..buttons.Length()? {
                let button = buttons.GetElement(button_index)?;
                let automation_id = button.CachedAutomationId().map(|value| value.to_string()).unwrap_or_default();
                let name = button.CachedName().map(|value| value.to_string()).unwrap_or_default();
                if is_leave_button(&automation_id, &name) {
                    return Ok(true);
                }
            }
        }
    }
    Ok(false)
}

#[cfg(test)]
mod tests {
    use super::is_leave_button;

    #[test]
    fn leave_button_matches_v1_labels() {
        assert!(is_leave_button("hangup-button", ""));
        assert!(is_leave_button("HANGUP-BUTTON", "Anything"));
        assert!(is_leave_button("", "Leave"));
        assert!(is_leave_button("", "leave meeting"));
        assert!(is_leave_button("", "Hang up (Ctrl+Shift+H)"));
        assert!(is_leave_button("", "Quitter la réunion"));
        assert!(is_leave_button("", "QUITTER LA RÉUNION"));
        assert!(is_leave_button("", "Raccrocher (Ctrl+Maj+H)"));
        assert!(!is_leave_button("", "Leave a comment"));
        assert!(!is_leave_button("", "Leaves"));
        assert!(!is_leave_button("join-button", "Rejoindre"));
    }
}
