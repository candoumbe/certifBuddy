use chrono::Utc;
use serde::Serialize;
use tauri::{AppHandle, Manager};

use super::runtime::{AppState, MAIN, show_main_window, with_controller};
use crate::review_scheduler::ReviewOutcome;
use crate::storage::cards::{CardContentInput, CardRecord, create_card, delete_card, get_cards, update_card};
use crate::storage::database::{StorageError, StorageResult};
use crate::storage::packages::{delete_package, rename_package};
use crate::storage::reviews::get_review_events;
use crate::storage::settings::{AppSettings, equal_percentages, get_settings, save_settings};

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CommandError {
    #[serde(flatten)]
    pub storage: StorageError,
    /// Domain errors the UI reports with a dedicated message instead of the storage dialog.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub code: Option<&'static str>,
}

impl From<StorageError> for CommandError {
    fn from(storage: StorageError) -> Self {
        Self { storage, code: None }
    }
}

pub(super) type CommandResult<T> = Result<T, CommandError>;

pub(super) fn database(app: &AppHandle) -> crate::storage::database::LocalDatabase {
    app.state::<AppState>().controller.lock().unwrap_or_else(|poisoned| poisoned.into_inner()).database.clone()
}

pub(super) fn reload(app: &AppHandle) -> StorageResult<()> {
    with_controller(app, |controller| controller.reload())
}

#[tauri::command(async)]
pub fn get_snapshot(app: AppHandle) -> super::controller::Snapshot {
    with_controller(&app, |controller| controller.snapshot())
}

#[tauri::command(async)]
pub fn start_assistant(app: AppHandle) {
    with_controller(&app, |controller| controller.start_assistant());
}

#[tauri::command(async)]
pub fn pause_assistant(app: AppHandle) {
    with_controller(&app, |controller| controller.pause_assistant());
}

#[tauri::command(async)]
pub fn present_review(app: AppHandle) {
    with_controller(&app, |controller| controller.present_review());
}

#[tauri::command(async)]
pub fn toggle_companion_visibility(app: AppHandle) {
    with_controller(&app, |controller| controller.toggle_companion_visibility());
}

#[tauri::command(async)]
pub fn companion_click(app: AppHandle) {
    with_controller(&app, |controller| controller.companion_click());
}

#[tauri::command(async)]
pub fn companion_hide(app: AppHandle) {
    with_controller(&app, |controller| controller.hide_companion());
}

#[tauri::command(async)]
pub fn companion_toggle_assistant(app: AppHandle) {
    with_controller(&app, |controller| controller.toggle_assistant());
}

#[tauri::command(async)]
pub fn invitation_start(app: AppHandle) {
    with_controller(&app, |controller| controller.invitation_start());
}

#[tauri::command(async)]
pub fn invitation_snooze(app: AppHandle) {
    with_controller(&app, |controller| controller.invitation_snooze());
}

fn parse_outcome(value: &str) -> Option<ReviewOutcome> {
    Some(match value {
        "again" => ReviewOutcome::Again,
        "hard" => ReviewOutcome::Hard,
        "good" => ReviewOutcome::Good,
        "easy" => ReviewOutcome::Easy,
        _ => return None,
    })
}

#[tauri::command(async)]
pub fn prompt_answer(app: AppHandle, solicitation_id: String, outcome: String) {
    if let Some(outcome) = parse_outcome(&outcome) {
        with_controller(&app, |controller| controller.prompt_answer(&solicitation_id, outcome));
    }
}

#[tauri::command(async)]
pub fn prompt_hide(app: AppHandle, solicitation_id: String) {
    with_controller(&app, |controller| controller.prompt_hide(&solicitation_id));
}

#[tauri::command(async)]
pub fn prompt_another(app: AppHandle, solicitation_id: String) {
    with_controller(&app, |controller| controller.prompt_another(&solicitation_id));
}

#[tauri::command(async)]
pub fn show_main(app: AppHandle, section: Option<String>) {
    show_main_window(&app);
    if let Some(section) = section {
        let _ = tauri::Emitter::emit_to(&app, MAIN, "navigate", section);
    }
}

/// Applies a partial update to the stored settings, like v1 `settings with { … }`.
#[tauri::command(async)]
pub fn update_settings(app: AppHandle, patch: serde_json::Value) -> CommandResult<AppSettings> {
    let connection = database(&app).open()?;
    let current = get_settings(&connection)?;
    let mut value = serde_json::to_value(&current).expect("settings serialize");
    if let (Some(target), Some(changes)) = (value.as_object_mut(), patch.as_object()) {
        for (key, change) in changes {
            if !target.contains_key(key) {
                return Err(StorageError::invalid(format!("Réglage inconnu : {key}.")).into());
            }
            target.insert(key.clone(), change.clone());
        }
    }
    let updated: AppSettings =
        serde_json::from_value(value).map_err(|error| StorageError::invalid(format!("Réglages invalides : {error}.")))?;
    save_settings(&connection, &updated)?;
    let saved = get_settings(&connection)?;
    drop(connection);
    with_controller(&app, |controller| controller.apply_settings(saved.clone()));
    Ok(saved)
}

/// Saves the review selection like `UpdateReviewPackageSelection`.
#[tauri::command(async)]
pub fn save_review_selection(
    app: AppHandle,
    package_ids: Vec<String>,
    active_package_id: Option<String>,
) -> CommandResult<AppSettings> {
    let connection = database(&app).open()?;
    let mut settings = get_settings(&connection)?;
    let was_enabled = settings.assistant_enabled;
    let has_reviewable = with_controller(&app, |controller| {
        controller
            .packages
            .iter()
            .any(|summary| summary.card_count > 0 && package_ids.contains(&summary.package.id))
    });
    settings.review_package_percentages = if settings.review_package_percentages.is_none() || package_ids.is_empty() {
        None
    } else {
        Some(equal_percentages(&package_ids)?)
    };
    settings.active_package_id = active_package_id;
    settings.assistant_enabled = was_enabled && has_reviewable;
    settings.review_package_ids = Some(package_ids);
    save_settings(&connection, &settings)?;
    let saved = get_settings(&connection)?;
    drop(connection);
    with_controller(&app, |controller| {
        let result = controller.reload();
        if was_enabled && !saved.assistant_enabled {
            controller.pause_session();
        }
        result
    })?;
    Ok(saved)
}

#[tauri::command(async)]
pub fn get_package_cards(app: AppHandle, package_id: String) -> CommandResult<Vec<CardRecord>> {
    let connection = database(&app).open()?;
    Ok(get_cards(&connection, &package_id, true)?)
}

#[tauri::command(async)]
pub fn rename_package_command(app: AppHandle, package_id: String, name: String) -> CommandResult<bool> {
    let connection = database(&app).open()?;
    let renamed = rename_package(&connection, &package_id, &name)?;
    drop(connection);
    reload(&app)?;
    Ok(renamed)
}

#[tauri::command(async)]
pub fn delete_package_command(app: AppHandle, package_id: String) -> CommandResult<bool> {
    // The prompt card may belong to the deleted package; v1 closes the prompt before deleting.
    let deletes_prompt_card = {
        let connection = database(&app).open()?;
        let cards = get_cards(&connection, &package_id, true)?;
        with_controller(&app, |controller| {
            controller.prompt_card_id().is_some_and(|id| cards.iter().any(|card| card.id == id))
        })
    };
    let was_enabled = with_controller(&app, |controller| controller.settings.assistant_enabled);
    if deletes_prompt_card {
        with_controller(&app, |controller| controller.close_prompt_if_open());
    }
    let mut connection = database(&app).open()?;
    let deleted = delete_package(&mut connection, &package_id)?;
    drop(connection);
    with_controller(&app, |controller| {
        let result = controller.reload();
        if was_enabled && !controller.settings.assistant_enabled {
            controller.pause_session();
        }
        result
    })?;
    Ok(deleted)
}

#[tauri::command(async)]
pub fn create_card_command(app: AppHandle, package_id: String, content: CardContentInput) -> CommandResult<String> {
    let mut connection = database(&app).open()?;
    let count: i64 = connection
        .query_row("SELECT COUNT(*) FROM cards WHERE package_id = ?1", [&package_id], |row| row.get(0))
        .map_err(|error| StorageError::invalid(error.to_string()))?;
    if count >= crate::storage::cards::MAXIMUM_CARDS {
        return Err(CommandError {
            storage: StorageError::invalid("card limit reached".to_owned()),
            code: Some("cardLimit"),
        });
    }
    let id = create_card(&mut connection, &package_id, content.into_content()?, Utc::now())?;
    drop(connection);
    reload(&app)?;
    Ok(id)
}

#[tauri::command(async)]
pub fn update_card_command(
    app: AppHandle,
    card_id: String,
    content: CardContentInput,
    review_level: Option<i64>,
    require_plain_active: bool,
) -> CommandResult<bool> {
    let mut connection = database(&app).open()?;
    let updated = update_card(&mut connection, &card_id, content.into_content()?, review_level, require_plain_active)?;
    let package: Option<String> = connection
        .query_row("SELECT package_id FROM cards WHERE id = ?1", [&card_id], |row| row.get(0))
        .ok();
    let card = match package {
        Some(package_id) => get_cards(&connection, &package_id, true)?.into_iter().find(|card| card.id == card_id),
        None => None,
    };
    drop(connection);
    with_controller(&app, |controller| {
        if let Some(card) = card {
            controller.refresh_prompt_card(card);
        }
        controller.reload()
    })?;
    Ok(updated)
}

#[tauri::command(async)]
pub fn delete_card_command(app: AppHandle, package_id: String, card_id: String) -> CommandResult<bool> {
    let mut connection = database(&app).open()?;
    let deleted = delete_card(&mut connection, &package_id, &card_id)?;
    drop(connection);
    if deleted {
        with_controller(&app, |controller| controller.close_prompt_after_card_deletion(&card_id));
    }
    reload(&app)?;
    Ok(deleted)
}

#[tauri::command(async)]
pub fn get_review_events_command(app: AppHandle, package_id: Option<String>) -> CommandResult<Vec<crate::storage::reviews::ReviewEvent>> {
    let connection = database(&app).open()?;
    Ok(get_review_events(&connection, package_id.as_deref())?)
}

#[tauri::command(async)]
pub fn application_version(app: AppHandle) -> String {
    app.package_info().version.to_string()
}

/// Card editor validation (`CardEditorWindow.SaveCard_Click`): returns the v1 message key, if any.
#[tauri::command(async)]
pub fn validate_card_content(content: CardContentInput) -> Option<String> {
    let content = match content.into_content() {
        Ok(content) => content,
        Err(_) => return Some("CardImageInvalid".into()),
    };
    let error = crate::core::cards::validate_and_normalize(content).err()?;
    let key = if error == "A question is required." {
        "QuestionRequired"
    } else if error == "An answer is required." {
        "AnswerRequired"
    } else if error.contains("image is invalid") {
        "CardImageInvalid"
    } else if error.contains("language tag") {
        "CardEditorLanguageInvalid"
    } else if error.contains("tag") {
        "CardEditorTagsInvalid"
    } else {
        "CardEditorChoicesInvalid"
    };
    Some(key.into())
}

/// Reads a PNG/JPEG chosen in the editor; `None` when it is not a valid card image.
#[tauri::command(async)]
pub fn read_card_image(path: String) -> Option<String> {
    let metadata = std::fs::metadata(&path).ok()?;
    if metadata.len() < 1 || metadata.len() > crate::core::cards::MAXIMUM_IMAGE_SIZE_BYTES as u64 {
        return None;
    }
    let data = std::fs::read(&path).ok()?;
    if crate::core::cards::image_validation_error(&data).is_some() {
        return None;
    }
    use base64::Engine;
    Some(base64::engine::general_purpose::STANDARD.encode(data))
}
