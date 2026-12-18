//! Operating-system integration ported from the v1 WPF application: single instance,
//! launch at startup, Teams meeting detection, session lock / suspend and updates.

pub mod session;
pub mod single_instance;
pub mod startup;
pub mod teams;
pub mod updates;

use tauri::{AppHandle, Manager};

use crate::app::runtime::AppState;

/// Current UI language, used for messages shown outside the controller notices.
pub(crate) fn current_language(app: &AppHandle) -> String {
    app.try_state::<AppState>()
        .map(|state| {
            state
                .controller
                .lock()
                .unwrap_or_else(|poisoned| poisoned.into_inner())
                .settings
                .ui_language
                .clone()
        })
        .unwrap_or_else(|| "fr".to_owned())
}

/// Shows a modal message box from a worker thread, like the v1 `MessageBox.Show` calls.
/// Returns `true` when the user accepted (OK / Yes).
pub(crate) fn blocking_message(
    app: &AppHandle,
    kind: tauri_plugin_dialog::MessageDialogKind,
    title: String,
    message: String,
    yes_no: bool,
) -> bool {
    use tauri_plugin_dialog::{DialogExt, MessageDialogButtons};
    let mut dialog = app.dialog().message(message).title(title).kind(kind);
    if yes_no {
        dialog = dialog.buttons(MessageDialogButtons::YesNo);
    }
    if let Some(window) = app
        .get_webview_window(crate::app::runtime::MAIN)
        .filter(|window| window.is_visible().unwrap_or(false))
    {
        dialog = dialog.parent(&window);
    }
    dialog.blocking_show()
}

/// Startup registration of this executable, official builds only: the entry is shared with v1,
/// and pointing it at a test build would replace v1 at the next session.
fn apply_startup(app: &AppHandle, enabled: bool) -> Result<(), String> {
    if !updates::is_official_build() {
        return Ok(());
    }
    startup::apply(app, enabled)
}

#[derive(serde::Serialize)]
#[serde(untagged)]
pub enum StartupSettingError {
    Startup { startup: String },
    Storage(crate::app::commands::CommandError),
}

impl From<crate::storage::database::StorageError> for StartupSettingError {
    fn from(error: crate::storage::database::StorageError) -> Self {
        Self::Storage(error.into())
    }
}

/// `LaunchAtStartup_Changed`: saves the preference then registers; a registration failure
/// restores the previous preference and is reported as `{ startup: message }`.
#[tauri::command(async)]
pub fn set_launch_at_startup(app: AppHandle, enabled: bool) -> Result<(), StartupSettingError> {
    use crate::storage::settings::{get_settings, save_settings};
    let database = app
        .state::<AppState>()
        .controller
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .database
        .clone();
    let connection = database.open()?;
    let previous = get_settings(&connection)?;
    let mut updated = previous.clone();
    updated.launch_at_startup = enabled;
    save_settings(&connection, &updated)?;
    let result = match apply_startup(&app, enabled) {
        Ok(()) => Ok(()),
        Err(message) => {
            save_settings(&connection, &previous)?;
            Err(StartupSettingError::Startup { startup: message })
        }
    };
    let saved = get_settings(&connection)?;
    drop(connection);
    crate::app::runtime::with_controller(&app, |controller| controller.apply_settings(saved));
    result
}

/// Starts the platform services once the controller is available, in the v1 `OnStartup` order:
/// startup registration sync, update check, activation listener, then the main window timers.
pub fn start(app: &AppHandle, instance: single_instance::Instance) {
    let launch_at_startup = app
        .state::<AppState>()
        .controller
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .settings
        .launch_at_startup;
    // The startup entry is rewritten on every launch so that it follows the executable location;
    // a registration failure must not prevent the application from starting.
    let _ = apply_startup(app, launch_at_startup);
    updates::start_startup_check(app.clone());
    single_instance::start_activation_listener(app.clone(), instance);
    teams::start(app.clone());
    session::start(app.clone());
}
