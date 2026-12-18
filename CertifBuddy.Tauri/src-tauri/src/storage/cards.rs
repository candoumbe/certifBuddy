use std::collections::HashMap;

use base64::{Engine, engine::general_purpose::STANDARD};
use chrono::{DateTime, Utc};
use rusqlite::{Connection, Transaction, params};
use serde::{Deserialize, Serialize};

use super::database::{StorageError, StorageResult};
use super::dates::{format_date, parse_date};
use crate::core::cards::{CardChoice, CardContent, CardType, validate_and_normalize};
use crate::core::deck::{DeckCard, parse_deck_card, serialize_deck_card};
use crate::core::identifiers::is_valid_identifier;

pub const MAXIMUM_CARDS: i64 = 5000;

#[derive(Debug, Clone, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CardRecord {
    pub id: String,
    pub uid: String,
    pub package_id: String,
    pub position: i64,
    pub question: String,
    pub answer: String,
    pub explanation: Option<String>,
    pub language: Option<String>,
    pub created_at: String,
    pub tags: Vec<String>,
    pub review_level: i64,
    #[serde(rename = "type")]
    pub card_type: CardType,
    pub choices: Vec<CardChoice>,
    /// Base64 PNG or JPEG data.
    pub image_data: Option<String>,
    pub answer_image_data: Option<String>,
    pub deck_content: Option<DeckCard>,
}

/// Card content as sent by the editor; images are base64 encoded.
#[derive(Debug, Clone, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct CardContentInput {
    pub question: String,
    pub answer: String,
    pub explanation: Option<String>,
    pub language: Option<String>,
    #[serde(default)]
    pub tags: Vec<String>,
    #[serde(rename = "type", default)]
    pub card_type: CardType,
    #[serde(default)]
    pub choices: Vec<CardChoice>,
    pub image_data: Option<String>,
    pub answer_image_data: Option<String>,
}

impl CardContentInput {
    pub fn into_content(self) -> StorageResult<CardContent> {
        let decode = |value: Option<String>| {
            value
                .map(|data| {
                    STANDARD
                        .decode(data)
                        .map_err(|_| StorageError::invalid("The image data is invalid."))
                })
                .transpose()
        };
        Ok(CardContent {
            question: self.question,
            answer: self.answer,
            explanation: self.explanation,
            language: self.language,
            tags: self.tags,
            card_type: self.card_type,
            choices: self.choices,
            image_data: decode(self.image_data)?,
            answer_image_data: decode(self.answer_image_data)?,
            deck_content: None,
        })
    }
}

pub fn parse_stored_deck_content(json: Option<String>) -> StorageResult<Option<DeckCard>> {
    json.map(|value| {
        parse_deck_card(&value).map_err(|error| {
            StorageError::corrupted(
                "Le contenu d’une carte v2 dans la base locale est invalide.",
                error,
            )
        })
    })
    .transpose()
}

pub fn get_cards(
    connection: &Connection,
    package_id: &str,
    active: bool,
) -> StorageResult<Vec<CardRecord>> {
    let mut statement = connection.prepare(
        "SELECT cards.id, cards.uid, package_id, position, question, answer, explanation, language,
                created_at, type, image_data, answer_image_data, state.level, deck_content
         FROM cards
         INNER JOIN card_review_state AS state ON state.card_id = cards.id
         WHERE package_id = ?1 AND is_active = ?2
         ORDER BY position",
    )?;
    let rows = statement
        .query_map(params![package_id, i32::from(active)], |row| {
            Ok((
                row.get::<_, String>(0)?,
                row.get::<_, Option<String>>(1)?,
                row.get::<_, String>(2)?,
                row.get::<_, i64>(3)?,
                row.get::<_, String>(4)?,
                row.get::<_, String>(5)?,
                row.get::<_, Option<String>>(6)?,
                row.get::<_, Option<String>>(7)?,
                row.get::<_, String>(8)?,
                row.get::<_, String>(9)?,
                row.get::<_, Option<Vec<u8>>>(10)?,
                row.get::<_, Option<Vec<u8>>>(11)?,
                row.get::<_, i64>(12)?,
                row.get::<_, Option<String>>(13)?,
            ))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    if rows.is_empty() {
        return Ok(Vec::new());
    }

    let mut tags: HashMap<String, Vec<String>> = HashMap::new();
    let mut statement = connection.prepare(
        "SELECT tags.card_id, tags.tag FROM card_tags AS tags
         INNER JOIN cards ON cards.id = tags.card_id
         WHERE cards.package_id = ?1 AND cards.is_active = ?2
         ORDER BY cards.position, tags.position",
    )?;
    for row in statement.query_map(params![package_id, i32::from(active)], |row| {
        Ok((row.get::<_, String>(0)?, row.get::<_, String>(1)?))
    })? {
        let (card_id, tag) = row?;
        tags.entry(card_id).or_default().push(tag);
    }

    let mut choices: HashMap<String, Vec<CardChoice>> = HashMap::new();
    let mut statement = connection.prepare(
        "SELECT choices.card_id, choices.text, choices.is_correct FROM card_choices AS choices
         INNER JOIN cards ON cards.id = choices.card_id
         WHERE cards.package_id = ?1 AND cards.is_active = ?2
         ORDER BY cards.position, choices.position",
    )?;
    for row in statement.query_map(params![package_id, i32::from(active)], |row| {
        Ok((
            row.get::<_, String>(0)?,
            row.get::<_, String>(1)?,
            row.get::<_, i64>(2)?,
        ))
    })? {
        let (card_id, text, is_correct) = row?;
        choices.entry(card_id).or_default().push(CardChoice {
            text,
            is_correct: is_correct == 1,
        });
    }

    rows.into_iter()
        .map(|row| {
            let (
                id,
                uid,
                package_id,
                position,
                question,
                answer,
                explanation,
                language,
                created_at,
                card_type,
                image,
                answer_image,
                level,
                deck,
            ) = row;
            Ok(CardRecord {
                uid: uid.unwrap_or_else(|| id.clone()),
                tags: tags.remove(&id).unwrap_or_default(),
                choices: choices.remove(&id).unwrap_or_default(),
                id,
                package_id,
                position,
                question,
                answer,
                explanation,
                language,
                created_at: format_date(parse_date(&created_at)?),
                review_level: level,
                card_type: CardType::from_database(&card_type),
                image_data: image.map(|data| STANDARD.encode(data)),
                answer_image_data: answer_image.map(|data| STANDARD.encode(data)),
                deck_content: parse_stored_deck_content(deck)?,
            })
        })
        .collect()
}

pub(crate) fn insert_tags(
    transaction: &Transaction<'_>,
    card_id: &str,
    tags: &[String],
) -> StorageResult<()> {
    for (position, tag) in tags.iter().enumerate() {
        transaction.execute(
            "INSERT INTO card_tags (card_id, tag, position) VALUES (?1, ?2, ?3)",
            params![card_id, tag, position as i64],
        )?;
    }
    Ok(())
}

pub(crate) fn insert_choices(
    transaction: &Transaction<'_>,
    card_id: &str,
    choices: &[CardChoice],
) -> StorageResult<()> {
    for (position, choice) in choices.iter().enumerate() {
        transaction.execute(
            "INSERT INTO card_choices (card_id, position, text, is_correct) VALUES (?1, ?2, ?3, ?4)",
            params![card_id, position as i64, choice.text, i32::from(choice.is_correct)],
        )?;
    }
    Ok(())
}

fn normalize(content: CardContent) -> StorageResult<CardContent> {
    validate_and_normalize(content).map_err(StorageError::invalid)
}

pub fn create_card(
    connection: &mut Connection,
    package_id: &str,
    content: CardContent,
    created_at: DateTime<Utc>,
) -> StorageResult<String> {
    if !is_valid_identifier(package_id) {
        return Err(StorageError::invalid(
            "L’identifiant doit respecter les règles d’identifiant ASCII.",
        ));
    }
    let content = normalize(content)?;
    let card_id = uuid::Uuid::new_v4().to_string();
    let transaction = connection.transaction()?;
    let position: i64 = transaction.query_row(
        "SELECT COALESCE(MAX(position), -1) + 1 FROM cards WHERE package_id = ?1",
        [package_id],
        |row| row.get(0),
    )?;
    if position >= MAXIMUM_CARDS {
        return Err(StorageError::invalid(format!(
            "Un paquet ne peut pas contenir plus de {MAXIMUM_CARDS} cartes."
        )));
    }
    let created = format_date(created_at);
    transaction.execute(
        "INSERT INTO cards (id, uid, package_id, position, question, answer, explanation, language,
                            created_at, type, image_data, answer_image_data, deck_content, is_active)
         VALUES (?1, ?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10, ?11, ?12, 1)",
        params![
            card_id,
            package_id,
            position,
            content.question,
            content.answer,
            content.explanation,
            content.language,
            created,
            content.card_type.to_database(),
            content.image_data,
            content.answer_image_data,
            content.deck_content.as_ref().map(serialize_deck_card),
        ],
    )?;
    transaction.execute(
        "INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at) VALUES (?1, 0, ?2, NULL)",
        params![card_id, created],
    )?;
    insert_tags(&transaction, &card_id, &content.tags)?;
    insert_choices(&transaction, &card_id, &content.choices)?;
    transaction.execute(
        "UPDATE packages SET updated_at = ?1 WHERE id = ?2",
        params![created, package_id],
    )?;
    transaction.commit()?;
    Ok(card_id)
}

/// Updates content and optionally the level; returns false when the card no longer qualifies.
pub fn update_card(
    connection: &mut Connection,
    card_id: &str,
    content: CardContent,
    review_level: Option<i64>,
    require_plain_active: bool,
) -> StorageResult<bool> {
    if card_id.trim().is_empty() {
        return Err(StorageError::invalid("Identifiant de carte manquant."));
    }
    if review_level.is_some_and(|level| level < 0) {
        return Err(StorageError::invalid(
            "Le niveau de révision doit être positif ou nul.",
        ));
    }
    let content = normalize(content)?;
    let transaction = connection.transaction()?;
    let updated = transaction.execute(
        "UPDATE cards
         SET question = ?1, answer = ?2, explanation = ?3, language = ?4, type = ?5,
             image_data = ?6, answer_image_data = ?7, deck_content = ?8
         WHERE id = ?9 AND (?10 = 0 OR (is_active = 1 AND deck_content IS NULL))",
        params![
            content.question,
            content.answer,
            content.explanation,
            content.language,
            content.card_type.to_database(),
            content.image_data,
            content.answer_image_data,
            content.deck_content.as_ref().map(serialize_deck_card),
            card_id,
            i32::from(require_plain_active),
        ],
    )?;
    if updated == 0 {
        transaction.commit()?;
        return Ok(false);
    }
    if let Some(level) = review_level {
        if transaction.execute(
            "UPDATE card_review_state SET level = ?1 WHERE card_id = ?2",
            params![level, card_id],
        )? != 1
        {
            return Err(StorageError::corrupted(
                "La carte n’a pas d’état de révision.",
                format!("La carte « {card_id} » n’a pas d’état de révision."),
            ));
        }
    }
    transaction.execute("DELETE FROM card_tags WHERE card_id = ?1", [card_id])?;
    insert_tags(&transaction, card_id, &content.tags)?;
    transaction.execute("DELETE FROM card_choices WHERE card_id = ?1", [card_id])?;
    insert_choices(&transaction, card_id, &content.choices)?;
    transaction.execute(
        "UPDATE packages SET updated_at = ?1 WHERE id = (SELECT package_id FROM cards WHERE id = ?2)",
        params![format_date(Utc::now()), card_id],
    )?;
    transaction.commit()?;
    Ok(true)
}

pub fn delete_card(
    connection: &mut Connection,
    package_id: &str,
    card_id: &str,
) -> StorageResult<bool> {
    if package_id.trim().is_empty() || card_id.trim().is_empty() {
        return Err(StorageError::invalid("Identifiant manquant."));
    }
    let transaction = connection.transaction()?;
    let deleted = transaction.execute(
        "DELETE FROM cards WHERE id = ?1 AND package_id = ?2",
        params![card_id, package_id],
    )? > 0;
    if deleted {
        transaction.execute(
            "UPDATE packages SET updated_at = ?1 WHERE id = ?2",
            params![format_date(Utc::now()), package_id],
        )?;
    }
    transaction.commit()?;
    Ok(deleted)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::storage::packages::tests::{database, insert_package};

    fn content(question: &str) -> CardContent {
        CardContent {
            question: question.into(),
            answer: "Réponse".into(),
            tags: vec!["t1".into(), "t2".into()],
            ..Default::default()
        }
    }

    #[test]
    fn created_cards_are_appended_with_initial_review_state_and_tags() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "P1", "Paquet", 1);
        let now = Utc::now();
        let id = create_card(&mut connection, "P1", content("Nouvelle"), now).unwrap();
        let cards = get_cards(&connection, "P1", true).unwrap();
        let card = cards.iter().find(|card| card.id == id).unwrap();
        assert_eq!(
            (card.position, card.review_level, card.uid.as_str()),
            (1, 0, id.as_str())
        );
        assert_eq!(card.tags, vec!["t1", "t2"]);
        let due: String = connection
            .query_row(
                "SELECT due_at FROM card_review_state WHERE card_id = ?1",
                [&id],
                |row| row.get(0),
            )
            .unwrap();
        assert_eq!(due, format_date(now));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn update_replaces_content_and_respects_plain_active_condition() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "P1", "Paquet", 2);
        let mut qcm = content("QCM");
        qcm.card_type = CardType::Qcm;
        qcm.answer = String::new();
        qcm.choices = vec![
            CardChoice {
                text: "A".into(),
                is_correct: true,
            },
            CardChoice {
                text: "B".into(),
                is_correct: false,
            },
        ];
        assert!(update_card(&mut connection, "P1-0", qcm, Some(3), true).unwrap());
        let card = get_cards(&connection, "P1", true).unwrap().remove(0);
        assert_eq!(
            (
                card.card_type,
                card.answer.as_str(),
                card.review_level,
                card.choices.len()
            ),
            (CardType::Qcm, "A", 3, 2)
        );

        connection
            .execute("UPDATE cards SET is_active = 0 WHERE id = 'P1-1'", [])
            .unwrap();
        assert!(!update_card(&mut connection, "P1-1", content("X"), None, true).unwrap());
        assert!(update_card(&mut connection, "P1-1", content("X"), None, false).unwrap());
        assert!(update_card(&mut connection, "P1-0", content(" "), None, false).is_err());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn delete_only_removes_cards_from_the_given_package() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "P1", "Paquet", 1);
        insert_package(&connection, "P2", "Autre", 1);
        assert!(!delete_card(&mut connection, "P2", "P1-0").unwrap());
        assert!(delete_card(&mut connection, "P1", "P1-0").unwrap());
        assert!(get_cards(&connection, "P1", true).unwrap().is_empty());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }
}
