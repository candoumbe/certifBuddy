use std::sync::Mutex;
use std::time::Duration;

use tauri::{AppHandle, Emitter, Manager, WebviewUrl, WebviewWindowBuilder};
use tauri_plugin_dialog::{DialogExt, MessageDialogKind};

use super::controller::{Controller, NoticeKind};

pub struct AppState {
    pub controller: Mutex<Controller>,
}

pub const MAIN: &str = "main";
pub const COMPANION: &str = "companion";
pub const INVITATION: &str = "invitation";
pub const PROMPT: &str = "prompt";

/// Runs an operation on the controller, then publishes the resulting state to every window.
pub fn with_controller<T>(app: &AppHandle, operation: impl FnOnce(&mut Controller) -> T) -> T {
    let state = app.state::<AppState>();
    let waiting = super::trace::Section::enter("with_controller: waiting for controller lock");
    let mut controller = state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
    drop(waiting);
    let _held = super::trace::Section::enter("with_controller: holding controller lock");
    let result = {
        let _section = super::trace::Section::enter("operation");
        operation(&mut controller)
    };
    publish(app, &mut controller);
    result
}

fn overlay_builder<'a>(app: &'a AppHandle, label: &'a str, width: f64, height: f64) -> WebviewWindowBuilder<'a, tauri::Wry, AppHandle> {
    WebviewWindowBuilder::new(app, label, WebviewUrl::App(format!("index.html?window={label}").into()))
        .title("Certif Buddy")
        .inner_size(width, height)
        .decorations(false)
        .transparent(true)
        .shadow(false)
        .resizable(false)
        .always_on_top(true)
        .skip_taskbar(true)
        .focused(false)
        // `NonActivatingWindow`: WS_EX_NOACTIVATE on Windows.
        .focusable(false)
        .visible(false)
}

/// Creates the hidden overlay windows (companion, invitation, review prompt).
pub fn create_overlay_windows(app: &AppHandle) -> tauri::Result<()> {
    overlay_builder(app, COMPANION, 128.0, 128.0).build()?;
    overlay_builder(app, INVITATION, 452.0, 160.0).build()?;
    overlay_builder(app, PROMPT, 500.0, 620.0).build()?;
    Ok(())
}

fn set_visible(app: &AppHandle, label: &str, visible: bool) {
    if let Some(window) = app.get_webview_window(label) {
        let is_visible = window.is_visible().unwrap_or(false);
        if visible && !is_visible {
            let _ = window.show();
        } else if !visible && is_visible {
            let _ = window.hide();
        }
    }
}

pub fn publish(app: &AppHandle, controller: &mut Controller) {
    let snapshot = controller.snapshot();
    {
        let _section = super::trace::Section::enter("publish: emit snapshot");
        let _ = app.emit("snapshot", &snapshot);
    }
    {
        let _section = super::trace::Section::enter("publish: overlay sync");
        super::overlay::sync(app, controller, &snapshot);
    }
    let _section = super::trace::Section::enter("publish: window visibility, events, notices");
    // The companion hides itself once its disappear animation has played (`companion_hidden`).
    if snapshot.companion.visible {
        set_visible(app, COMPANION, true);
    }
    set_visible(app, INVITATION, snapshot.invitation.as_ref().is_some_and(|invitation| invitation.visible));
    set_visible(
        app,
        PROMPT,
        snapshot.prompt.as_ref().is_some_and(|prompt| prompt.visible) || snapshot.bubble_preview,
    );
    for event in controller.character_events.drain(..) {
        let _ = app.emit_to(COMPANION, "character", &event);
    }
    if controller.statistics_dirty {
        controller.statistics_dirty = false;
        let _ = app.emit_to(MAIN, "statistics-changed", ());
    }
    for notice in controller.notices.drain(..) {
        let kind = match notice.kind {
            NoticeKind::Information => MessageDialogKind::Info,
            NoticeKind::Warning => MessageDialogKind::Warning,
            NoticeKind::Error => MessageDialogKind::Error,
        };
        let mut dialog = app.dialog().message(notice.message).title(notice.title).kind(kind);
        if let Some(window) = app.get_webview_window(MAIN).filter(|window| window.is_visible().unwrap_or(false)) {
            dialog = dialog.parent(&window);
        }
        dialog.show(|_| {});
    }
}

/// Starts the one-second review timer (`_reviewTimer`).
pub fn start_timer(app: AppHandle) {
    std::thread::spawn(move || loop {
        std::thread::sleep(Duration::from_secs(1));
        with_controller(&app, Controller::tick);
    });
}

pub fn show_main_window(app: &AppHandle) {
    if let Some(window) = app.get_webview_window(MAIN) {
        let _ = window.unminimize();
        let _ = window.show();
        let _ = window.set_focus();
    }
}

/// `ExitApplication`: closes the session, the companion and the tray, then quits.
pub fn exit_application(app: &AppHandle) {
    with_controller(app, Controller::close);
    app.exit(0);
}

/// `HideToTray`: the first time, tells the user the application keeps running in the background.
pub fn notify_running_in_background(app: &AppHandle) {
    use std::sync::atomic::{AtomicBool, Ordering};
    use tauri_plugin_notification::NotificationExt;
    static SHOWN: AtomicBool = AtomicBool::new(false);
    if SHOWN.swap(true, Ordering::SeqCst) {
        return;
    }
    let language = {
        let state = app.state::<AppState>();
        let controller = state.controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        controller.settings.ui_language.clone()
    };
    let _ = app
        .notification()
        .builder()
        .title(crate::core::text::text("ApplicationTitle", &language))
        .body(crate::core::text::text("RunningInBackground", &language))
        .show();
}
