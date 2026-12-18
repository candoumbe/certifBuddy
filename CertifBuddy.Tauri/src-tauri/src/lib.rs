pub mod app;
pub mod core;
pub mod platform;
pub mod review_scheduler;
pub mod storage;
pub mod transfer;

use std::sync::Mutex;

use tauri::{Manager, WindowEvent};
use tauri_plugin_dialog::{DialogExt, MessageDialogKind};

use app::controller::{Controller, storage_error_message};
use app::runtime::{self, AppState};
use storage::database::{LocalDatabase, default_database_path};

fn startup_failure(app: &tauri::AppHandle, message: String) {
    app.dialog()
        .message(message)
        .title(core::text::text("ApplicationTitle", "fr"))
        .kind(MessageDialogKind::Error)
        .blocking_show();
    app.exit(1);
}

/// `MessageBox.Show` before the Tauri runtime exists.
fn early_message(message: &str, error: bool) {
    #[cfg(windows)]
    platform::single_instance::startup_message_box(&core::text::text("ApplicationTitle", "fr"), message, error);
    #[cfg(not(windows))]
    eprintln!("{message} ({error})");
}

pub fn run() {
    // `SingleInstanceCoordinator`: a second instance (v1 or v2) activates the first one and quits.
    let instance = match platform::single_instance::acquire() {
        Ok(platform::single_instance::Acquisition::Primary(instance)) => instance,
        Ok(platform::single_instance::Acquisition::Secondary(secondary)) => {
            if !secondary.notify_existing_instance() {
                early_message(&core::text::text("StartupInstanceUnresponsive", "fr"), false);
            }
            return;
        }
        Err(error) => {
            early_message(
                &format!(
                    "{}\n{}",
                    core::text::text("StartupFailure", "fr"),
                    core::text::format("StorageDiagnostic", "fr", &[&error])
                ),
                true,
            );
            return;
        }
    };
    let background_start = platform::startup::is_background_start(std::env::args().skip(1));

    let builder = tauri::Builder::default();
    #[cfg(not(windows))]
    let builder = builder
        .plugin(tauri_plugin_single_instance::init(|app, _arguments, _cwd| {
            runtime::show_main_window(app);
        }))
        .plugin(tauri_plugin_autostart::init(
            tauri_plugin_autostart::MacosLauncher::LaunchAgent,
            Some(vec![platform::startup::BACKGROUND_ARGUMENT]),
        ));
    builder
        .plugin(tauri_plugin_opener::init())
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_notification::init())
        .setup(move |app| {
            let handle = app.handle().clone();
            let path = match default_database_path() {
                Ok(path) => path,
                Err(error) => {
                    startup_failure(&handle, error.message);
                    return Ok(());
                }
            };
            let database = LocalDatabase::new(path.clone());
            let controller = database.initialize().and_then(|()| Controller::new(database));
            let controller = match controller {
                Ok(controller) => controller,
                Err(error) => {
                    let lines = storage_error_message("StartupFailure", &error, "fr");
                    let mut lines: Vec<&str> = lines.splitn(3, '\n').collect();
                    let location = core::text::format("StorageDatabaseLocation", "fr", &[&path.display()]);
                    lines.insert(2.min(lines.len()), &location);
                    startup_failure(&handle, lines.join("\n"));
                    return Ok(());
                }
            };
            app.manage(AppState { controller: Mutex::new(controller) });
            app.manage(app::overlay::OverlayState(Mutex::new(app::overlay::Overlay::default())));
            app::trace::start_watchdog(handle.clone());
            runtime::create_overlay_windows(&handle)?;
            // From here on the main thread must never wait for the controller or overlay locks:
            // a command may hold them while it waits for the main thread (window getters such as
            // the monitor list). The rest of the startup therefore runs on its own thread.
            std::thread::Builder::new()
                .name("startup".into())
                .spawn(move || {
                    if let Err(error) = app::overlay::create_tray(&handle) {
                        eprintln!("notification area icon unavailable: {error}");
                    }
                    app::overlay::start(handle.clone());
                    // Startup registration, update check, activation listener, Teams detection
                    // (which shows the companion after its first check) and session events.
                    platform::start(&handle, instance);
                    runtime::start_timer(handle.clone());
                    // `StartInBackground`: the startup entry only starts the companion.
                    if !background_start {
                        runtime::show_main_window(&handle);
                    }
                })
                .expect("the startup thread starts");
            Ok(())
        })
        .on_window_event(|window, event| {
            if window.label() == runtime::MAIN {
                if let WindowEvent::CloseRequested { api, .. } = event {
                    // `CloseToTrayHook`: closing the window only hides it; the companion keeps running.
                    api.prevent_close();
                    let _ = window.hide();
                    // Off the main thread: it must never wait for the controller lock.
                    let app = window.app_handle().clone();
                    std::thread::spawn(move || {
                        runtime::with_controller(&app, |controller| controller.bubble_preview = false);
                        runtime::notify_running_in_background(&app);
                    });
                }
            }
        })
        .invoke_handler(tauri::generate_handler![
            app::transfer_commands::import_package_file,
            app::transfer_commands::apply_package_import,
            app::transfer_commands::cancel_package_import,
            app::transfer_commands::pending_import_view,
            app::transfer_commands::confirm_import_review,
            app::transfer_commands::save_import_template,
            app::transfer_commands::export_package_file,
            app::transfer_commands::load_library,
            app::transfer_commands::library_status,
            app::transfer_commands::library_cards,
            app::transfer_commands::download_library_package,
            app::statistics_commands::get_statistics_summary,
            app::statistics_commands::get_statistics_timeline,
            app::commands::get_snapshot,
            app::commands::start_assistant,
            app::commands::pause_assistant,
            app::commands::present_review,
            app::commands::toggle_companion_visibility,
            app::commands::companion_click,
            app::commands::companion_hide,
            app::commands::companion_toggle_assistant,
            app::commands::invitation_start,
            app::commands::invitation_snooze,
            app::commands::prompt_answer,
            app::commands::prompt_hide,
            app::commands::prompt_another,
            app::commands::show_main,
            app::commands::update_settings,
            app::commands::save_review_selection,
            app::commands::get_package_cards,
            app::commands::rename_package_command,
            app::commands::delete_package_command,
            app::commands::create_card_command,
            app::commands::update_card_command,
            app::commands::delete_card_command,
            app::commands::get_review_events_command,
            app::commands::application_version,
            app::commands::validate_card_content,
            app::commands::read_card_image,
            app::overlay::companion_pointer_down,
            app::overlay::companion_pointer_move,
            app::overlay::companion_pointer_up,
            app::overlay::companion_hit_mask,
            app::overlay::companion_hidden,
            app::overlay::companion_context_menu,
            app::overlay::bubble_height,
            app::overlay::bubble_layout,
            app::overlay::set_bubble_preview,
            app::overlay::prompt_close_stale,
            platform::set_launch_at_startup,
            platform::updates::check_for_updates,
        ])
        .run(tauri::generate_context!())
        .expect("error while running tauri application");
}
