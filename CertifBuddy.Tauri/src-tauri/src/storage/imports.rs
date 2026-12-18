//! Ports of the v1 `LocalStore` import/export members: package creation, deck v2 import
//! (preview/apply with stable card identities), deck drafts, export and library links.

use std::collections::{HashMap, HashSet};

use rusqlite::{Connection, OptionalExtension, Transaction, params, types::ValueRef};
use serde::Serialize;
use sha2::{Digest, Sha256};

use super::cards::{get_cards, insert_choices, insert_tags, parse_stored_deck_content};
use super::database::StorageError;
use super::dates::format_date;
use super::packages::get_package;
use crate::core::cards::image_validation_error;
use crate::core::deck::{DeckCard, serialize_deck_card};
use crate::core::identifiers::is_valid_identifier;
use crate::transfer::imported_package::{
    ExportError, NewCard, NewPackage, PackageImportRecords, argument_message, from_plain_card, from_records,
    imported_card_of,
};
use crate::transfer::validator::validate;
use crate::transfer::{DeckV2, json};

const MAXIMUM_CARDS_PER_PACKAGE: usize = 5000;

/// Errors of the v1 import members: an argument/data error shown as is, a
/// `LocalStorageException`, or a `DeckImportConflictException`.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum ImportError {
    Invalid(String),
    Storage(StorageError),
    Conflict,
}

impl From<StorageError> for ImportError {
    fn from(error: StorageError) -> Self {
        Self::Storage(error)
    }
}

impl From<rusqlite::Error> for ImportError {
    fn from(error: rusqlite::Error) -> Self {
        Self::Storage(error.into())
    }
}

impl std::fmt::Display for ImportError {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match self {
            Self::Invalid(message) => formatter.write_str(message),
            Self::Storage(error) => error.fmt(formatter),
            Self::Conflict => formatter.write_str("Le deck a changé depuis la préparation du brouillon."),
        }
    }
}

pub type ImportResult<T> = Result<T, ImportError>;

/// Port of `DeckImportChangeSummary`.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckImportChangeSummary {
    pub added: usize,
    pub modified: usize,
    pub removed: usize,
}

/// Port of `DeckDraftChange`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckDraftChange {
    pub kind: &'static str,
    pub uid: String,
    pub before_position: Option<i64>,
    pub after_position: Option<i64>,
    pub before: Option<DeckCard>,
    pub after: Option<DeckCard>,
}

/// Port of `DeckDraftPreview`.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct DeckDraftPreview {
    pub revision: String,
    pub operation: &'static str,
    pub previous_title: Option<String>,
    pub previous_language: Option<String>,
    pub changes: Vec<DeckDraftChange>,
}

fn argument(message: &str, parameter: &str) -> ImportError {
    ImportError::Invalid(argument_message(message, parameter))
}

fn is_guid(value: &str) -> bool {
    value.len() == 36 && uuid::Uuid::parse_str(value).is_ok()
}

/// Port of `LocalStore.ValidatePackage`.
fn validate_package(
    package: &NewPackage,
    cards: &[NewCard],
    package_parameter: &str,
    cards_parameter: &str,
) -> ImportResult<()> {
    if !is_valid_identifier(&package.id) {
        return Err(argument("L’identifiant doit respecter les règles d’identifiant ASCII.", package_parameter));
    }
    if !(1..=MAXIMUM_CARDS_PER_PACKAGE).contains(&cards.len()) {
        return Err(argument(
            &format!("Un paquet doit contenir entre 1 et {MAXIMUM_CARDS_PER_PACKAGE} cartes."),
            cards_parameter,
        ));
    }
    let rich = cards.iter().filter(|card| card.deck_content.is_some()).count();
    if rich > 0 {
        if rich != cards.len() {
            return Err(argument(
                "Un deck ne peut pas mélanger le format de carte v2 et les cartes legacy.",
                cards_parameter,
            ));
        }
        let mut ordered: Vec<&NewCard> = cards.iter().collect();
        ordered.sort_by_key(|card| card.position);
        let deck = DeckV2 {
            uid: package.id.clone(),
            title: package.name.clone(),
            language: package.language.clone(),
            cards: ordered.iter().map(|card| card.deck_content.clone().expect("rich card")).collect(),
        };
        validate(&deck, true).map_err(|error| ImportError::Invalid(error.message))?;
        if ordered
            .iter()
            .any(|card| !card.uid.eq_ignore_ascii_case(&card.deck_content.as_ref().expect("rich card").uid))
        {
            return Err(argument("Les identifiants locaux doivent correspondre aux UID du deck.", cards_parameter));
        }
    }
    for card in cards {
        if !is_guid(&card.id) {
            return Err(argument("L’identifiant doit être un GUID au format texte.", cards_parameter));
        }
        if !is_valid_identifier(&card.uid) {
            return Err(argument("L’identifiant doit respecter les règles d’identifiant ASCII.", cards_parameter));
        }
        if !card.package_id.eq_ignore_ascii_case(&package.id) {
            return Err(argument("Toutes les cartes doivent appartenir au paquet créé.", cards_parameter));
        }
        if card.deck_content.is_none() && card.question.trim().is_empty() && card.image_data.is_none() {
            return Err(argument("A card requires question text or an image.", cards_parameter));
        }
        if card.image_data.as_deref().is_some_and(|data| image_validation_error(data).is_some()) {
            return Err(argument("The card image is invalid.", cards_parameter));
        }
        if card.answer_image_data.as_deref().is_some_and(|data| image_validation_error(data).is_some()) {
            return Err(argument("The answer image is invalid.", cards_parameter));
        }
    }
    Ok(())
}

fn validate_deck_import(records: &PackageImportRecords) -> ImportResult<()> {
    if records.cards.iter().any(|card| card.deck_content.is_none()) {
        return Err(argument("Un import v2 doit contenir uniquement des cartes v2.", "records"));
    }
    validate_package(&records.package, &records.cards, "records", "records")
}

/// Port of `LocalStore.CreatePackage`.
pub fn create_package(
    connection: &mut Connection,
    records: &PackageImportRecords,
    library_source: Option<&str>,
) -> ImportResult<()> {
    if library_source.is_some_and(|source| source.trim().is_empty()) {
        return Err(argument("The value cannot be an empty string or composed entirely of whitespace.", "librarySource"));
    }
    validate_package(&records.package, &records.cards, "package", "cards")?;
    let transaction = connection.transaction()?;
    insert_package(&transaction, records, library_source)?;
    transaction.commit()?;
    Ok(())
}

fn insert_package(
    transaction: &Transaction<'_>,
    records: &PackageImportRecords,
    library_source: Option<&str>,
) -> ImportResult<()> {
    let package = &records.package;
    transaction.execute(
        "INSERT INTO packages (id, name, created_at, updated_at, library_source, language)
         VALUES (?1, ?2, ?3, ?4, ?5, ?6)",
        params![
            package.id,
            package.name,
            format_date(package.created_at),
            format_date(package.updated_at),
            library_source,
            package.language
        ],
    )?;
    for card in &records.cards {
        transaction.execute(
            "INSERT INTO cards (id, uid, package_id, position, question, answer, explanation, language, created_at,
                                type, image_data, answer_image_data, deck_content, is_active)
             VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10, ?11, ?12, ?13, 1)",
            params![
                card.id,
                card.uid,
                card.package_id,
                card.position,
                card.question,
                card.answer,
                card.explanation,
                card.language,
                format_date(card.created_at),
                card.card_type.to_database(),
                card.image_data,
                card.answer_image_data,
                card.deck_content.as_ref().map(serialize_deck_card),
            ],
        )?;
        insert_choices(transaction, &card.id, &card.choices)?;
        transaction.execute(
            "INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at) VALUES (?1, 0, ?2, NULL)",
            params![card.id, format_date(records.imported_at)],
        )?;
        insert_tags(transaction, &card.id, &card.tags)?;
    }
    Ok(())
}

/// Port of `LocalStore.PreviewDeckImport`.
pub fn preview_deck_import(connection: &Connection, records: &PackageImportRecords) -> ImportResult<DeckImportChangeSummary> {
    validate_deck_import(records)?;
    calculate_deck_import_changes(connection, records)
}

fn calculate_deck_import_changes(
    connection: &Connection,
    records: &PackageImportRecords,
) -> ImportResult<DeckImportChangeSummary> {
    let mut statement = connection.prepare("SELECT uid, deck_content, is_active FROM cards WHERE package_id = ?1")?;
    let rows = statement
        .query_map([&records.package.id], |row| {
            Ok((row.get::<_, String>(0)?, row.get::<_, Option<String>>(1)?, row.get::<_, i64>(2)?))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    let mut existing: HashMap<String, (Option<String>, bool)> = HashMap::new();
    for (uid, content, is_active) in rows {
        let content = parse_stored_deck_content(content)?.as_ref().map(serialize_deck_card);
        existing.insert(uid.to_uppercase(), (content, is_active == 1));
    }
    let mut added = 0;
    let mut modified = 0;
    let mut incoming = HashSet::new();
    for card in &records.cards {
        let key = card.uid.to_uppercase();
        let content = card.deck_content.as_ref().map(serialize_deck_card);
        match existing.get(&key) {
            Some((stored, true)) if *stored != content => modified += 1,
            Some((_, true)) => {}
            _ => added += 1,
        }
        incoming.insert(key);
    }
    let removed = existing.iter().filter(|(uid, (_, active))| *active && !incoming.contains(*uid)).count();
    Ok(DeckImportChangeSummary { added, modified, removed })
}

/// Port of `LocalStore.ApplyDeckImport`: upserts cards by UID, archives the missing ones and
/// keeps their identities, review states and history.
pub fn apply_deck_import(
    connection: &mut Connection,
    records: &PackageImportRecords,
    expected_revision: Option<&str>,
) -> ImportResult<DeckImportChangeSummary> {
    validate_deck_import(records)?;
    let transaction = connection.transaction()?;
    if let Some(expected) = expected_revision {
        if expected != deck_revision(&transaction, &records.package.id)? {
            return Err(ImportError::Conflict);
        }
    }
    let changes = calculate_deck_import_changes(&transaction, records)?;
    let exists: i64 = transaction.query_row(
        "SELECT EXISTS (SELECT 1 FROM packages WHERE id = ?1)",
        [&records.package.id],
        |row| row.get(0),
    )?;
    if exists != 1 {
        insert_package(&transaction, records, None)?;
    } else {
        let package_id = &records.package.id;
        transaction.execute(
            "UPDATE packages SET name = ?1, language = ?2, updated_at = ?3 WHERE id = ?4",
            params![records.package.name, records.package.language, format_date(records.imported_at), package_id],
        )?;
        transaction.execute("UPDATE cards SET is_active = 0 WHERE package_id = ?1", [package_id])?;
        let last_incoming = records.cards.iter().map(|card| card.position).max().unwrap_or(0);
        move_deck_cards_to_temporary_positions(&transaction, package_id, last_incoming)?;
        let mut ordered: Vec<&NewCard> = records.cards.iter().collect();
        ordered.sort_by_key(|card| card.position);
        for card in ordered {
            let existing: Option<String> = transaction
                .query_row(
                    "SELECT id FROM cards WHERE package_id = ?1 AND uid = ?2",
                    params![package_id, card.uid],
                    |row| row.get(0),
                )
                .optional()?;
            match existing {
                None => insert_deck_card(&transaction, records, card)?,
                Some(existing_id) => update_deck_card(&transaction, &existing_id, card)?,
            }
        }
        compact_archived_deck_card_positions(&transaction, package_id, last_incoming + 1)?;
    }
    transaction.commit()?;
    Ok(changes)
}

fn move_deck_cards_to_temporary_positions(
    transaction: &Transaction<'_>,
    package_id: &str,
    last_incoming_position: i64,
) -> ImportResult<()> {
    let mut statement = transaction.prepare("SELECT id, position FROM cards WHERE package_id = ?1 ORDER BY position")?;
    let cards = statement
        .query_map([package_id], |row| Ok((row.get::<_, String>(0)?, row.get::<_, i64>(1)?)))?
        .collect::<Result<Vec<_>, _>>()?;
    let highest = cards.iter().map(|(_, position)| *position).max().unwrap_or(-1).max(last_incoming_position);
    if highest > i64::MAX - cards.len() as i64 {
        return Err(ImportError::Storage(StorageError::unavailable(
            "Une opération sur la base locale a échoué.",
            "Les positions des cartes du deck ne peuvent plus être déplacées.",
        )));
    }
    for (offset, (card_id, _)) in cards.iter().enumerate() {
        transaction.execute("UPDATE cards SET position = ?1 WHERE id = ?2", params![highest + 1 + offset as i64, card_id])?;
    }
    Ok(())
}

fn compact_archived_deck_card_positions(
    transaction: &Transaction<'_>,
    package_id: &str,
    first_archived_position: i64,
) -> ImportResult<()> {
    let mut statement =
        transaction.prepare("SELECT id FROM cards WHERE package_id = ?1 AND is_active = 0 ORDER BY position")?;
    let archived = statement.query_map([package_id], |row| row.get::<_, String>(0))?.collect::<Result<Vec<_>, _>>()?;
    for (offset, card_id) in archived.iter().enumerate() {
        transaction.execute(
            "UPDATE cards SET position = ?1 WHERE id = ?2",
            params![first_archived_position + offset as i64, card_id],
        )?;
    }
    Ok(())
}

fn insert_deck_card(transaction: &Transaction<'_>, records: &PackageImportRecords, card: &NewCard) -> ImportResult<()> {
    transaction.execute(
        "INSERT INTO cards (id, uid, package_id, position, question, answer, explanation, language, created_at,
                            type, image_data, answer_image_data, deck_content, is_active)
         VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, 'card', NULL, NULL, ?10, 1)",
        params![
            card.id,
            card.uid,
            card.package_id,
            card.position,
            card.question,
            card.answer,
            card.explanation,
            card.language,
            format_date(records.imported_at),
            card.deck_content.as_ref().map(serialize_deck_card),
        ],
    )?;
    transaction.execute(
        "INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at) VALUES (?1, 0, ?2, NULL)",
        params![card.id, format_date(records.imported_at)],
    )?;
    insert_tags(transaction, &card.id, &card.tags)?;
    Ok(())
}

fn update_deck_card(transaction: &Transaction<'_>, existing_id: &str, card: &NewCard) -> ImportResult<()> {
    transaction.execute(
        "UPDATE cards
         SET position = ?1, question = ?2, answer = ?3, explanation = ?4, language = ?5, deck_content = ?6, is_active = 1
         WHERE id = ?7",
        params![
            card.position,
            card.question,
            card.answer,
            card.explanation,
            card.language,
            card.deck_content.as_ref().map(serialize_deck_card),
            existing_id
        ],
    )?;
    transaction.execute("DELETE FROM card_tags WHERE card_id = ?1", [existing_id])?;
    transaction.execute("DELETE FROM card_choices WHERE card_id = ?1", [existing_id])?;
    insert_tags(transaction, existing_id, &card.tags)?;
    Ok(())
}

fn json_value(value: ValueRef<'_>) -> String {
    use base64::{Engine, engine::general_purpose::STANDARD};
    match value {
        ValueRef::Null => "null".into(),
        ValueRef::Integer(value) => value.to_string(),
        ValueRef::Real(value) => serde_json::to_string(&value).unwrap_or_else(|_| "null".into()),
        ValueRef::Text(value) => json::string(&String::from_utf8_lossy(value)),
        ValueRef::Blob(value) => json::string(&STANDARD.encode(value)),
    }
}

/// Port of `LocalStore.DeckRevision`: a SHA-256 of the stored deck, cards, tags and choices.
pub fn deck_revision(connection: &Connection, deck_id: &str) -> ImportResult<String> {
    const QUERIES: [&str; 4] = [
        "SELECT id, name, language, created_at, updated_at FROM packages WHERE id = ?1",
        "SELECT id, uid, position, question, answer, explanation, language, type, image_data,
                answer_image_data, deck_content, is_active
         FROM cards WHERE package_id = ?1 ORDER BY id",
        "SELECT tags.card_id, tags.position, tags.tag FROM card_tags AS tags
         JOIN cards ON cards.id = tags.card_id WHERE cards.package_id = ?1 ORDER BY tags.card_id, tags.position",
        "SELECT choices.card_id, choices.position, choices.text, choices.is_correct FROM card_choices AS choices
         JOIN cards ON cards.id = choices.card_id WHERE cards.package_id = ?1 ORDER BY choices.card_id, choices.position",
    ];
    let mut hash = Sha256::new();
    for query in QUERIES {
        hash.update([0u8]);
        let mut statement = connection.prepare(query)?;
        let columns = statement.column_count();
        let mut rows = statement.query([deck_id])?;
        while let Some(row) = rows.next()? {
            let values = (0..columns)
                .map(|index| row.get_ref(index).map(json_value))
                .collect::<Result<Vec<_>, _>>()?;
            let bytes = format!("[{}]", values.join(",")).into_bytes();
            hash.update((bytes.len() as i32).to_le_bytes());
            hash.update(&bytes);
        }
    }
    Ok(hash.finalize().iter().map(|byte| format!("{byte:02X}")).collect())
}

fn export_error(error: ExportError) -> ImportError {
    ImportError::Invalid(error.message().to_owned())
}

/// Port of `LocalStore.PreviewDeckDraft`.
pub fn preview_deck_draft(connection: &mut Connection, records: &PackageImportRecords) -> ImportResult<DeckDraftPreview> {
    validate_deck_import(records)?;
    let transaction = connection.transaction()?;
    let package_id = &records.package.id;
    let package = get_package(&transaction, package_id)?;
    let revision = deck_revision(&transaction, package_id)?;
    let old_cards = match &package {
        Some(package) => get_cards(&transaction, &package.id, true)?,
        None => Vec::new(),
    };
    let previous: Vec<DeckCard> = match &package {
        Some(package) if !old_cards.is_empty() => from_records(package, &old_cards).map_err(export_error)?.cards,
        _ => Vec::new(),
    };
    let archived = match &package {
        Some(package) => get_cards(&transaction, &package.id, false)?,
        None => Vec::new(),
    };
    let mut changes = Vec::new();
    let mut incoming = HashSet::new();
    let mut ordered: Vec<&NewCard> = records.cards.iter().collect();
    ordered.sort_by_key(|card| card.position);
    for card in ordered {
        let content = card.deck_content.clone().expect("validated deck import");
        incoming.insert(content.uid.to_uppercase());
        match previous.iter().position(|old| old.uid.eq_ignore_ascii_case(&content.uid)) {
            None => {
                let old = archived.iter().find(|old| old.uid.eq_ignore_ascii_case(&content.uid));
                let before = match old {
                    Some(old) => Some(match &old.deck_content {
                        Some(content) => content.clone(),
                        None => from_plain_card(&imported_card_of(old), &old.uid).map_err(|error| ImportError::Invalid(error.message))?,
                    }),
                    None => None,
                };
                changes.push(DeckDraftChange {
                    kind: if old.is_some() { "reactivated" } else { "added" },
                    uid: content.uid.clone(),
                    before_position: None,
                    after_position: Some(card.position),
                    before,
                    after: Some(content),
                });
            }
            Some(index) => {
                let old = &previous[index];
                if serialize_deck_card(old) != serialize_deck_card(&content) || index as i64 != card.position {
                    changes.push(DeckDraftChange {
                        kind: "modified",
                        uid: content.uid.clone(),
                        before_position: Some(index as i64),
                        after_position: Some(card.position),
                        before: Some(old.clone()),
                        after: Some(content),
                    });
                }
            }
        }
    }
    for (index, card) in previous.iter().enumerate() {
        if !incoming.contains(&card.uid.to_uppercase()) {
            changes.push(DeckDraftChange {
                kind: "archived",
                uid: card.uid.clone(),
                before_position: Some(index as i64),
                after_position: None,
                before: Some(card.clone()),
                after: None,
            });
        }
    }
    transaction.commit()?;
    Ok(DeckDraftPreview {
        revision,
        operation: if package.is_none() { "create" } else { "update" },
        previous_title: package.as_ref().map(|package| package.name.clone()),
        previous_language: package.and_then(|package| package.language),
        changes,
    })
}

/// Port of `LocalStore.ExportDeck`; `Ok(None)` when the deck does not exist.
pub fn export_deck(connection: &Connection, deck_id: &str) -> ImportResult<Option<DeckV2>> {
    if !is_valid_identifier(deck_id) {
        return Err(argument("L’identifiant doit respecter les règles d’identifiant ASCII.", "deckId"));
    }
    let Some(package) = get_package(connection, deck_id)? else {
        return Ok(None);
    };
    let cards = get_cards(connection, &package.id, true)?;
    from_records(&package, &cards).map(Some).map_err(export_error)
}

/// Port of `LocalStore.GetLibraryPackageLinks`: library identifier → package id.
pub fn get_library_package_links(connection: &Connection) -> ImportResult<HashMap<String, String>> {
    let mut statement = connection.prepare("SELECT library_source, id FROM packages WHERE library_source IS NOT NULL")?;
    let links = statement
        .query_map([], |row| Ok((row.get::<_, String>(0)?, row.get::<_, String>(1)?)))?
        .collect::<Result<HashMap<_, _>, _>>()?;
    Ok(links)
}

/// Port of `LocalStore.LinkLibraryPackagesByName`: links older packages to the library entry with
/// the same title; returns the number of packages linked.
pub fn link_library_packages_by_name(connection: &mut Connection, entries: &[(String, String)]) -> ImportResult<usize> {
    if entries.iter().any(|(source, title)| source.trim().is_empty() || title.trim().is_empty()) {
        return Err(argument("The value cannot be an empty string or composed entirely of whitespace.", "entries"));
    }
    if entries.is_empty() {
        return Ok(0);
    }
    let transaction = connection.transaction()?;
    let mut linked = 0;
    for (source, title) in entries {
        linked += transaction.execute(
            "UPDATE packages
             SET library_source = ?1
             WHERE id = (
                 SELECT id FROM packages
                 WHERE library_source IS NULL AND name = ?2
                 ORDER BY created_at, id
                 LIMIT 1)
               AND NOT EXISTS (SELECT 1 FROM packages WHERE library_source = ?1)",
            params![source, title.trim()],
        )?;
    }
    transaction.commit()?;
    Ok(linked)
}

#[cfg(test)]
mod tests {
    use chrono::{TimeZone, Utc};

    use super::*;
    use crate::core::cards::CardContent;
    use crate::core::deck::{DeckChoice, DeckElement, DeckOption, KIND_RADIO, LAYOUT_INLINE, LAYOUT_STACKED, SECTION_QUESTION};
    use crate::storage::cards::update_card;
    use crate::storage::packages::tests::{database, insert_package};
    use crate::storage::packages::{delete_package, rename_package};
    use crate::storage::reviews::get_review_events;
    use crate::transfer::imported_package::{ImportedCard, ImportedPackage};
    use crate::transfer::parser::tests::Fixture;
    use crate::transfer::tests::card;
    use crate::transfer::{bdeck, parser, template};

    fn at(hour: u32) -> chrono::DateTime<Utc> {
        Utc.with_ymd_and_hms(2026, 11, 17, hour, 0, 0).unwrap()
    }

    fn records(uid: &str, title: &str, cards: Vec<DeckCard>) -> PackageImportRecords {
        let deck = DeckV2 { uid: uid.into(), title: title.into(), language: Some("fr".into()), cards };
        ImportedPackage::from_deck_v2(&deck).unwrap().create_records(title, at(8)).unwrap()
    }

    fn summary(added: usize, modified: usize, removed: usize) -> DeckImportChangeSummary {
        DeckImportChangeSummary { added, modified, removed }
    }

    fn review(connection: &Connection, card_id: &str) {
        connection
            .execute(
                "INSERT INTO review_events (id, card_id, shown_at, answered_at, outcome, level_before, level_after, due_at_before, due_at_after)
                 VALUES (?1, ?2, '2026-11-17T09:00:00.000Z', '2026-11-17T09:01:00.000Z', 'good', 0, 1, '2026-11-17T08:00:00.000Z', '2026-11-18T09:01:00.000Z')",
                params![uuid::Uuid::new_v4().to_string(), card_id],
            )
            .unwrap();
        connection
            .execute("UPDATE card_review_state SET level = 1, due_at = '2026-11-18T09:01:00.000Z' WHERE card_id = ?1", [card_id])
            .unwrap();
    }

    fn state(connection: &Connection, card_id: &str) -> (i64, String) {
        connection
            .query_row("SELECT level, due_at FROM card_review_state WHERE card_id = ?1", [card_id], |row| Ok((row.get(0)?, row.get(1)?)))
            .unwrap()
    }

    #[test]
    fn create_package_persists_title_order_tags_and_review_state() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let package = ImportedPackage {
            title: "  Persisté  ".into(),
            cards: vec![
                ImportedCard { question: "Même question".into(), answer: "Même réponse".into(), tags: vec!["tag".into()], ..Default::default() },
                ImportedCard { question: "Même question".into(), answer: "Même réponse".into(), ..Default::default() },
            ],
            uid: None,
            language: None,
        };
        let records = package.create_records(&package.title, at(12)).unwrap();
        create_package(&mut connection, &records, None).unwrap();
        let stored = get_cards(&connection, &records.package.id, true).unwrap();
        assert_eq!(get_package(&connection, &records.package.id).unwrap().unwrap().name, "Persisté");
        assert_eq!(stored.iter().map(|card| card.position).collect::<Vec<_>>(), vec![0, 1]);
        assert_eq!(stored[0].tags, vec!["tag"]);
        assert_eq!(state(&connection, &stored[0].id), (0, format_date(at(12))));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn stale_plain_card_editor_cannot_overwrite_imported_or_archived_cards() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "P1", "Paquet", 2);
        let uid: String = connection.query_row("SELECT uid FROM cards WHERE id = 'P1-0'", [], |row| row.get(0)).unwrap();
        apply_deck_import(&mut connection, &records("P1", "Paquet", vec![card(&uid, "Imported", "Answer")]), None).unwrap();
        let stale = CardContent { question: "Stale".into(), answer: "Answer".into(), ..Default::default() };
        assert!(!update_card(&mut connection, "P1-0", stale.clone(), None, true).unwrap());
        assert!(!update_card(&mut connection, "P1-1", stale, None, true).unwrap());
        let retained = get_cards(&connection, "P1", true).unwrap();
        assert_eq!(retained.len(), 1);
        assert_eq!(retained[0].question, "Imported");
        assert!(retained[0].deck_content.is_some());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn draft_preview_detects_changes_and_rejects_concurrent_edits() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let first = records("DECK", "Deck", vec![card("A", "Initial", "A"), card("B", "Remove", "A")]);
        apply_deck_import(&mut connection, &first, None).unwrap();
        let original = get_cards(&connection, "DECK", true).unwrap().remove(0);
        review(&connection, &original.id);
        let review_state = state(&connection, &original.id);
        let proposal = records("DECK", "Deck", vec![card("A", "Updated", "A"), card("C", "New", "A")]);
        let preview = preview_deck_draft(&mut connection, &proposal).unwrap();
        let mut kinds: Vec<_> = preview.changes.iter().map(|change| format!("{}:{}", change.kind, change.uid)).collect();
        kinds.sort();
        assert_eq!(kinds, vec!["added:C", "archived:B", "modified:A"]);
        let modified = preview.changes.iter().find(|change| change.uid == "A").unwrap();
        assert_eq!(modified.before.as_ref().unwrap().question.as_deref(), Some("Initial"));
        assert_eq!(modified.after.as_ref().unwrap().question.as_deref(), Some("Updated"));

        rename_package(&connection, "DECK", "Concurrent").unwrap();
        assert_eq!(apply_deck_import(&mut connection, &proposal, Some(&preview.revision)), Err(ImportError::Conflict));
        assert_eq!(get_package(&connection, "DECK").unwrap().unwrap().name, "Concurrent");
        assert_eq!(get_cards(&connection, "DECK", true).unwrap().len(), 2);
        let refreshed = preview_deck_draft(&mut connection, &proposal).unwrap();
        apply_deck_import(&mut connection, &proposal, Some(&refreshed.revision)).unwrap();
        assert_eq!(get_cards(&connection, "DECK", true).unwrap()[0].id, original.id);
        assert_eq!(state(&connection, &original.id), review_state);
        assert_eq!(get_review_events(&connection, Some("DECK")).unwrap().len(), 1);
        let reactivated = preview_deck_draft(&mut connection, &first).unwrap();
        assert_eq!(reactivated.changes.iter().find(|change| change.uid == "B").unwrap().kind, "reactivated");
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn draft_preview_of_a_new_deck_rejects_concurrent_creation() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let new = records("NEW", "New", vec![card("Q1", "Q", "A")]);
        let preview = preview_deck_draft(&mut connection, &new).unwrap();
        assert_eq!(preview.operation, "create");
        apply_deck_import(&mut connection, &new, None).unwrap();
        assert_eq!(apply_deck_import(&mut connection, &new, Some(&preview.revision)), Err(ImportError::Conflict));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn apply_preserves_radio_layout_and_defaults_old_stored_cards_to_stacked() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let radio = |layout| {
            let mut deck_card = card("CARD", "Q", "");
            deck_card.answer = None;
            deck_card.elements = vec![DeckElement::Choice(DeckChoice {
                id: "RADIO".into(),
                kind: KIND_RADIO,
                section: SECTION_QUESTION,
                label: Some("Choice".into()),
                options: vec![DeckOption { id: "A".into(), label: "First".into() }, DeckOption { id: "B".into(), label: "Second".into() }],
                expected: Some("A".into()),
                layout,
            })];
            records("LAYOUT", "Layout", vec![deck_card])
        };
        apply_deck_import(&mut connection, &radio(LAYOUT_STACKED), None).unwrap();
        let stored: String = connection.query_row("SELECT deck_content FROM cards", [], |row| row.get(0)).unwrap();
        assert!(!stored.contains("\"Layout\""));
        let original = get_cards(&connection, "LAYOUT", true).unwrap().remove(0);
        assert_eq!(apply_deck_import(&mut connection, &radio(LAYOUT_INLINE), None).unwrap(), summary(0, 1, 0));
        let restored = get_cards(&connection, "LAYOUT", true).unwrap().remove(0);
        assert_eq!(restored.id, original.id);
        assert!(matches!(&restored.deck_content.as_ref().unwrap().elements[0], DeckElement::Choice(choice) if choice.layout == LAYOUT_INLINE));
        assert_eq!(preview_deck_import(&connection, &radio(LAYOUT_INLINE)).unwrap(), summary(0, 0, 0));
        let exported = export_deck(&connection, "LAYOUT").unwrap().unwrap();
        let compiled = bdeck::read(&bdeck::write(&exported, true).unwrap()).unwrap();
        assert!(matches!(&compiled.cards[0].elements[0], DeckElement::Choice(choice) if choice.layout == LAYOUT_INLINE));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn string_uids_ignore_case_without_merging_numeric_strings_or_history() {
        let fixture = Fixture::new();
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let source = |uid: &str, question: &str| {
            let yaml = format!(
                "schemaVersion: 2\nuid: \"{uid}\"\ntitle: Deck\ncards:\n  - uid: \"1\"\n    question: \"{question}\"\n    answer: A\n  - uid: \"01\"\n    question: Second\n    answer: A\n"
            );
            let deck = parser::parse(yaml.as_bytes(), &fixture.directory, true).unwrap();
            ImportedPackage::from_deck_v2(&deck).unwrap().create_records(&deck.title, at(8)).unwrap()
        };
        apply_deck_import(&mut connection, &source("deck-a", "Initial"), None).unwrap();
        let cards = get_cards(&connection, "deck-a", true).unwrap();
        let original = cards.iter().find(|card| card.uid == "1").unwrap().clone();
        let second = cards.iter().find(|card| card.uid == "01").unwrap().clone();
        assert_ne!(original.id, second.id);
        review(&connection, &original.id);
        let review_state = state(&connection, &original.id);
        assert_eq!(preview_deck_import(&connection, &source("DECK-A", "Initial")).unwrap(), summary(0, 0, 0));
        assert_eq!(apply_deck_import(&mut connection, &source("dEcK-a", "Updated"), None).unwrap(), summary(0, 1, 0));
        let cards = get_cards(&connection, "deck-a", true).unwrap();
        let updated = cards.iter().find(|card| card.uid == "1").unwrap();
        assert_eq!((updated.id.as_str(), updated.question.as_str()), (original.id.as_str(), "Updated"));
        assert_eq!(state(&connection, &updated.id), review_state);
        assert_eq!(cards.iter().find(|card| card.uid == "01").unwrap().id, second.id);
        apply_deck_import(&mut connection, &source("1", "Initial"), None).unwrap();
        apply_deck_import(&mut connection, &source("01", "Initial"), None).unwrap();
        let count: i64 = connection.query_row("SELECT COUNT(*) FROM packages", [], |row| row.get(0)).unwrap();
        assert_eq!(count, 3);
        assert_ne!(get_cards(&connection, "1", true).unwrap()[0].id, get_cards(&connection, "01", true).unwrap()[0].id);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn replacing_with_a_larger_deck_does_not_collide_with_archived_positions() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let initial = records("DECK", "Deck", vec![card("OLD", "Archived", "A")]);
        apply_deck_import(&mut connection, &initial, None).unwrap();
        let archived_id = get_cards(&connection, "DECK", true).unwrap()[0].id.clone();
        apply_deck_import(
            &mut connection,
            &records("DECK", "Deck", vec![card("N1", "First", "A"), card("N2", "Second", "A"), card("N3", "Third", "A")]),
            None,
        )
        .unwrap();
        let questions: Vec<_> = get_cards(&connection, "DECK", true).unwrap().into_iter().map(|card| card.question).collect();
        assert_eq!(questions, vec!["First", "Second", "Third"]);
        let active: i64 = connection.query_row("SELECT is_active FROM cards WHERE id = ?1", [&archived_id], |row| row.get(0)).unwrap();
        assert_eq!(active, 0);
        apply_deck_import(&mut connection, &initial, None).unwrap();
        assert_eq!(get_cards(&connection, "DECK", true).unwrap()[0].id, archived_id);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn upserts_within_the_deck_and_preserves_archived_history() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let original = records("D1", "Deck v2", vec![card("R", "Question initiale", "Réponse initiale"), card("X", "Question retirée", "Réponse retirée")]);
        create_package(&mut connection, &original, None).unwrap();
        let other = records("D2", "Autre deck", vec![card("R", "Même UID dans un autre deck", "Contenu indépendant")]);
        create_package(&mut connection, &other, None).unwrap();
        let other_card = get_cards(&connection, "D2", true).unwrap().remove(0);
        let cards = get_cards(&connection, "D1", true).unwrap();
        let removed_id = cards[1].id.clone();
        review(&connection, &removed_id);

        let updated = records("D1", "Deck v2 mis à jour", vec![card("R", "Question modifiée", "Réponse modifiée"), card("N", "Nouvelle question", "Nouvelle réponse")]);
        let preview = preview_deck_import(&connection, &updated).unwrap();
        assert_eq!(preview, summary(1, 1, 1));
        assert_eq!(get_cards(&connection, "D1", true).unwrap()[0].question, "Question initiale");
        assert_eq!(apply_deck_import(&mut connection, &updated, None).unwrap(), preview);
        let active = get_cards(&connection, "D1", true).unwrap();
        assert_eq!(active.len(), 2);
        assert_eq!((active[0].id.as_str(), active[0].question.as_str()), (cards[0].id.as_str(), "Question modifiée"));
        assert_eq!(get_package(&connection, "D1").unwrap().unwrap().name, "Deck v2 mis à jour");

        let restored = records("D1", "Deck v2 restauré", vec![card("X", "Question restaurée", "Réponse restaurée")]);
        assert_eq!(preview_deck_import(&connection, &restored).unwrap(), summary(1, 0, 2));
        apply_deck_import(&mut connection, &restored, None).unwrap();
        let back = get_cards(&connection, "D1", true).unwrap();
        assert_eq!((back.len(), back[0].id.as_str()), (1, removed_id.as_str()));
        assert_eq!(get_review_events(&connection, Some("D1")).unwrap().len(), 1);
        assert_eq!(get_cards(&connection, "D2", true).unwrap()[0], other_card);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn controls_only_and_image_only_cards_persist_without_invented_text() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let fixture = Fixture::new();
        let deck = bdeck::read(&bdeck::write(&fixture.parse(&template::create_yaml()).unwrap(), true).unwrap()).unwrap();
        let records = ImportedPackage::from_deck_v2(&deck).unwrap().create_records(&deck.title, at(12)).unwrap();
        apply_deck_import(&mut connection, &records, None).unwrap();
        let stored = get_cards(&connection, &deck.uid, true).unwrap();
        assert_eq!(stored.len(), 2);
        assert!(matches!(stored[1].deck_content.as_ref().unwrap().elements[..], [DeckElement::Choice(_)]));
        assert_eq!(stored[1].answer, "");
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn export_rebuilds_plain_cards_and_reports_missing_decks() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        insert_package(&connection, "P1", "Paquet", 2);
        let deck = export_deck(&connection, "P1").unwrap().unwrap();
        assert_eq!((deck.uid.as_str(), deck.title.as_str(), deck.cards.len()), ("P1", "Paquet", 2));
        assert_eq!(deck.cards[0].uid, "P1-0");
        assert_eq!(export_deck(&connection, "missing").unwrap(), None);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn library_links_follow_packages_and_link_seeded_packages_once() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "seeded", "AZ-900 Microsoft Azure Fundamentals", 1);
        connection
            .execute(
                "INSERT INTO packages (id, name, created_at, updated_at) VALUES ('homonym', 'AZ-900 Microsoft Azure Fundamentals', '2026-01-02T00:00:00.000Z', '2026-01-02T00:00:00.000Z')",
                [],
            )
            .unwrap();
        insert_package(&connection, "other", "Autre", 1);
        let entries = vec![
            ("09-az-900".to_owned(), "AZ-900 Microsoft Azure Fundamentals".to_owned()),
            ("29-psm1".to_owned(), "PSM I Professional Scrum Master".to_owned()),
        ];
        assert_eq!(link_library_packages_by_name(&mut connection, &entries).unwrap(), 1);
        assert_eq!(link_library_packages_by_name(&mut connection, &entries).unwrap(), 0);
        let links = get_library_package_links(&connection).unwrap();
        assert_eq!(links.len(), 1);
        assert_eq!(links["09-az-900"], "seeded");
        assert!(delete_package(&mut connection, "seeded").unwrap());
        assert!(get_library_package_links(&connection).unwrap().is_empty());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }
}
