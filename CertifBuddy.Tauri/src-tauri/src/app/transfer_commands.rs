//! Tauri commands of the package transfer slice: `.bdeck` import/export, the YAML template and
//! the bundled library (v1 `MainWindow.Packages`, `MainWindow.Library`, `LibraryWindow`).

use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::{Arc, Mutex, OnceLock};

use chrono::Utc;
use serde::{Deserialize, Serialize};
use tauri::{AppHandle, Manager};

use super::commands::{CommandError, database, reload};
use crate::storage::cards::get_cards;
use crate::storage::database::{LocalDatabase, StorageError};
use crate::storage::imports::{ImportError, apply_deck_import, create_package, get_library_package_links, preview_deck_import};
use crate::storage::packages::get_package;
use crate::transfer::file_reader::{read_package_file, translate_import_error};
use crate::transfer::import_review::PackageImportReview;
use crate::transfer::imported_package::{ImportedCard, ImportedPackage, PackageImportRecords, from_records};
use crate::transfer::library::{self, LibraryLoadError, LibraryPackage};
use crate::transfer::{bdeck, template};

type TransferResult<T> = Result<T, CommandError>;

/// An error the UI reports with a dedicated message box (`code`) carrying `message`.
fn coded(code: &'static str, message: impl Into<String>) -> CommandError {
    CommandError { storage: StorageError::invalid(message), code: Some(code) }
}

fn import_error(error: ImportError, code: &'static str) -> CommandError {
    match error {
        ImportError::Invalid(message) => coded(code, message),
        ImportError::Storage(storage) => storage.into(),
        ImportError::Conflict => coded(code, ImportError::Conflict.to_string()),
    }
}

fn join_error(error: tauri::Error) -> CommandError {
    StorageError::unavailable("Une opération sur la base locale a échoué.", error).into()
}

struct PendingImport {
    package: ImportedPackage,
    records: PackageImportRecords,
}

/// Imports read and previewed but not confirmed yet, like the records kept by v1 between
/// `PreviewDeckImport` and `ApplyDeckImport`.
fn pending() -> &'static Mutex<HashMap<String, PendingImport>> {
    static PENDING: OnceLock<Mutex<HashMap<String, PendingImport>>> = OnceLock::new();
    PENDING.get_or_init(Default::default)
}

fn take_pending(token: &str) -> TransferResult<PendingImport> {
    pending()
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .remove(token)
        .ok_or_else(|| StorageError::invalid("Aucun import n’a été confirmé.").into())
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckImportPreview {
    pub token: String,
    pub title: String,
    pub added: usize,
    pub modified: usize,
    pub removed: usize,
}

fn prepare_import(database: &LocalDatabase, path: &str, language: &str) -> TransferResult<(ImportedPackage, PackageImportRecords, DeckImportPreview)> {
    let package = read_package_file(std::path::Path::new(path), language).map_err(|message| coded("importFailed", message))?;
    let records = package.create_records(&package.title, Utc::now()).map_err(|message| coded("importFailed", message))?;
    let connection = database.open()?;
    let changes = preview_deck_import(&connection, &records).map_err(|error| import_error(error, "importFailed"))?;
    let preview = DeckImportPreview {
        token: uuid::Uuid::new_v4().to_string(),
        title: package.title.clone(),
        added: changes.added,
        modified: changes.modified,
        removed: changes.removed,
    };
    Ok((package, records, preview))
}

/// `ImportPackage_Click` up to the preview: reads the `.bdeck` and computes the change summary.
/// Errors with code `importFailed` are shown in an "Import failed" box; others are storage errors.
#[tauri::command(async)]
pub async fn import_package_file(app: AppHandle, path: String, language: String) -> TransferResult<DeckImportPreview> {
    let database = database(&app);
    let (package, records, preview) =
        tauri::async_runtime::spawn_blocking(move || prepare_import(&database, &path, &language)).await.map_err(join_error)??;
    pending()
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .insert(preview.token.clone(), PendingImport { package, records });
    Ok(preview)
}

/// Applies a previewed import (`ApplyDeckImport`); returns the package id.
#[tauri::command(async)]
pub fn apply_package_import(app: AppHandle, token: String) -> TransferResult<String> {
    let pending = take_pending(&token)?;
    let mut connection = database(&app).open()?;
    apply_deck_import(&mut connection, &pending.records, None).map_err(|error| import_error(error, "importFailed"))?;
    drop(connection);
    reload(&app)?;
    Ok(pending.records.package.id)
}

#[tauri::command(async)]
pub fn cancel_package_import(token: String) {
    pending().lock().unwrap_or_else(|poisoned| poisoned.into_inner()).remove(&token);
}

/// A card as displayed by the import preview and library card windows.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ImportedCardView {
    pub question: String,
    pub answer: String,
    pub explanation: Option<String>,
    pub language: Option<String>,
    pub tags_display: String,
    pub is_qcm: bool,
    pub choices_display: String,
    pub has_image: bool,
    pub has_answer_image: bool,
}

impl From<&ImportedCard> for ImportedCardView {
    fn from(card: &ImportedCard) -> Self {
        Self {
            question: card.question.clone(),
            answer: card.answer.clone(),
            explanation: card.explanation.clone(),
            language: card.language.clone(),
            tags_display: card.tags_display(),
            is_qcm: card.is_qcm(),
            choices_display: card.choices_display(),
            has_image: card.image_data.is_some(),
            has_answer_image: card.answer_image_data.is_some(),
        }
    }
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ImportedPackageView {
    pub title: String,
    pub cards: Vec<ImportedCardView>,
}

/// The cards of a pending import, for the `ImportPreviewWindow` port.
#[tauri::command(async)]
pub fn pending_import_view(token: String) -> TransferResult<ImportedPackageView> {
    let pending = pending().lock().unwrap_or_else(|poisoned| poisoned.into_inner());
    let import = pending.get(&token).ok_or_else(|| StorageError::invalid("Aucun import n’a été confirmé."))?;
    Ok(ImportedPackageView {
        title: import.package.title.clone(),
        cards: import.package.cards.iter().map(ImportedCardView::from).collect(),
    })
}

#[derive(Debug, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewedCardInput {
    pub question: String,
    pub answer: String,
    pub is_excluded: bool,
}

/// `ImportPreviewWindow.CreatePackage_Click`: creates the package from the corrected cards.
/// Code `packageNameInvalid` marks the name validation error shown under the name field.
#[tauri::command(async)]
pub fn confirm_import_review(
    app: AppHandle,
    token: String,
    name: String,
    cards: Vec<ReviewedCardInput>,
    language: String,
) -> TransferResult<String> {
    let records = {
        let pending = pending().lock().unwrap_or_else(|poisoned| poisoned.into_inner());
        let import = pending.get(&token).ok_or_else(|| StorageError::invalid("Aucun import n’a été confirmé."))?;
        let mut review = PackageImportReview::new(&import.package, &language);
        for (card, input) in review.cards.iter_mut().zip(cards) {
            card.question = input.question;
            card.answer = input.answer;
            card.is_excluded = input.is_excluded;
        }
        review.create_records(&name, Utc::now()).map_err(|message| {
            if message.contains("entre 1 et 100 caractères") {
                coded("packageNameInvalid", message)
            } else {
                coded("importFailed", message)
            }
        })?
    };
    let mut connection = database(&app).open()?;
    create_package(&mut connection, &records, None).map_err(|error| import_error(error, "importFailed"))?;
    drop(connection);
    take_pending(&token)?;
    reload(&app)?;
    Ok(records.package.id)
}

/// `DownloadImportTemplate_Click`: writes the YAML template (UTF-8 without BOM).
#[tauri::command(async)]
pub fn save_import_template(path: String) -> TransferResult<()> {
    std::fs::write(&path, template::create_yaml()).map_err(|error| coded("templateSaveFailed", error.to_string()))
}

fn export(database: &LocalDatabase, package_id: &str, path: &str) -> TransferResult<bool> {
    let connection = database.open()?;
    let Some(package) = get_package(&connection, package_id)? else {
        return Ok(false);
    };
    let cards = get_cards(&connection, &package.id, true)?;
    drop(connection);
    let deck = from_records(&package, &cards).map_err(|error| coded("exportFailed", error.message()))?;
    let compiled = bdeck::write(&deck, true).map_err(|error| coded("exportFailed", error.message))?;
    std::fs::write(path, compiled).map_err(|error| coded("exportFailed", error.to_string()))?;
    Ok(true)
}

/// `ExportPackage_Click` after the save dialog; `false` when the package no longer exists.
/// Code `exportFailed` carries the detail of `PackageExportFailedMessage`.
#[tauri::command(async)]
pub async fn export_package_file(app: AppHandle, package_id: String, path: String) -> TransferResult<bool> {
    let database = database(&app);
    let exported = tauri::async_runtime::spawn_blocking(move || export(&database, &package_id, &path))
        .await
        .map_err(join_error)??;
    if !exported {
        reload(&app)?;
    }
    Ok(exported)
}

fn library_directory(app: &AppHandle) -> PathBuf {
    let bundled = app
        .path()
        .resource_dir()
        .map(|directory| directory.join("default-packages"))
        .unwrap_or_default();
    if cfg!(debug_assertions) && !bundled.is_dir() {
        return PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("resources").join("default-packages");
    }
    bundled
}

type LoadedLibrary = Result<Arc<Vec<LibraryPackage>>, LibraryLoadError>;

/// The library is read once per run, failures included, like the v1 cached load task.
fn library_cache() -> &'static OnceLock<LoadedLibrary> {
    static LIBRARY: OnceLock<LoadedLibrary> = OnceLock::new();
    &LIBRARY
}

fn loaded_library(directory: PathBuf) -> LoadedLibrary {
    library_cache().get_or_init(|| library::load(&directory).map(Arc::new)).clone()
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct LibraryEntry {
    pub id: String,
    pub title: String,
    pub uid: Option<String>,
    pub card_count: usize,
}

/// Loads the bundled library (off the UI thread). Code `libraryLoadFailed` carries the detail
/// of `LibraryLoadFailed`, already translated like v1 `TranslateImportError`.
#[tauri::command(async)]
pub async fn load_library(app: AppHandle, language: String) -> TransferResult<Vec<LibraryEntry>> {
    let directory = library_directory(&app);
    let library = tauri::async_runtime::spawn_blocking(move || loaded_library(directory)).await.map_err(join_error)?;
    let packages = library.map_err(|error| {
        let message = if error.is_import_error { translate_import_error(&error.message, &language) } else { error.message };
        coded("libraryLoadFailed", message)
    })?;
    Ok(packages
        .iter()
        .map(|entry| LibraryEntry {
            id: entry.id.clone(),
            title: entry.title().to_owned(),
            uid: entry.package.uid.clone(),
            card_count: entry.card_count(),
        })
        .collect())
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct LibraryStatus {
    pub links: HashMap<String, String>,
    pub package_ids: Vec<String>,
}

/// The library links and installed package ids used to tell which entries are imported.
#[tauri::command(async)]
pub fn library_status(app: AppHandle) -> TransferResult<LibraryStatus> {
    let connection = database(&app).open()?;
    let links = get_library_package_links(&connection).map_err(|error| import_error(error, "libraryStatus"))?;
    let mut statement = connection.prepare("SELECT id FROM packages").map_err(StorageError::from)?;
    let package_ids = statement
        .query_map([], |row| row.get::<_, String>(0))
        .and_then(Iterator::collect)
        .map_err(StorageError::from)?;
    Ok(LibraryStatus { links, package_ids })
}

fn cached_entry(id: &str) -> TransferResult<LibraryPackage> {
    library_cache()
        .get()
        .and_then(|library| library.as_ref().ok())
        .and_then(|packages| packages.iter().find(|entry| entry.id == id).cloned())
        .ok_or_else(|| StorageError::invalid("Le paquet de bibliothèque est introuvable.").into())
}

/// `LibraryCardsWindow`: the cards of a library package.
#[tauri::command(async)]
pub fn library_cards(id: String) -> TransferResult<Vec<ImportedCardView>> {
    Ok(cached_entry(&id)?.package.cards.iter().map(ImportedCardView::from).collect())
}

#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DownloadedPackage {
    pub id: String,
    pub name: String,
}

/// `DownloadLibraryPackage_Click`: copies a library package into the store.
#[tauri::command(async)]
pub fn download_library_package(app: AppHandle, id: String) -> TransferResult<DownloadedPackage> {
    let entry = cached_entry(&id)?;
    let mut connection = database(&app).open()?;
    let (package_id, name) = library::download(&mut connection, &entry, Utc::now()).map_err(|error| match error {
        ImportError::Storage(storage) => CommandError::from(storage),
        other => StorageError::invalid(other.to_string()).into(),
    })?;
    drop(connection);
    reload(&app)?;
    Ok(DownloadedPackage { id: package_id, name })
}
