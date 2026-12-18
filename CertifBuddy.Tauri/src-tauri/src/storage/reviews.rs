use std::collections::{BTreeMap, HashMap, HashSet};

use chrono::{DateTime, Utc};
use rusqlite::{Connection, OptionalExtension, params, params_from_iter};
use serde::Serialize;

use super::database::{StorageError, StorageResult};
use super::dates::{format_date, parse_date};
use crate::review_scheduler::{
    CardReviewState, ReviewOutcome, calculate_next_state, select_next_card,
    select_next_card_by_package_frequency,
};

const UNIX_EPOCH_TICKS: i64 = 621_355_968_000_000_000;

pub fn to_ticks(value: DateTime<Utc>) -> i64 {
    UNIX_EPOCH_TICKS
        + value.timestamp() * 10_000_000
        + i64::from(value.timestamp_subsec_nanos() / 100)
}

pub fn from_ticks(ticks: i64) -> StorageResult<DateTime<Utc>> {
    let unix = ticks - UNIX_EPOCH_TICKS;
    DateTime::from_timestamp(
        unix.div_euclid(10_000_000),
        (unix.rem_euclid(10_000_000) * 100) as u32,
    )
    .ok_or_else(|| StorageError::invalid("Date hors limites."))
}

pub fn outcome_to_database(outcome: ReviewOutcome) -> &'static str {
    match outcome {
        ReviewOutcome::Again => "again",
        ReviewOutcome::Hard => "hard",
        ReviewOutcome::Good => "good",
        ReviewOutcome::Easy => "easy",
        ReviewOutcome::Passed => "passed",
        ReviewOutcome::NoResult => "no_result",
    }
}

pub fn outcome_from_database(value: &str) -> StorageResult<ReviewOutcome> {
    Ok(match value {
        "again" => ReviewOutcome::Again,
        "hard" => ReviewOutcome::Hard,
        "good" => ReviewOutcome::Good,
        "easy" => ReviewOutcome::Easy,
        "passed" => ReviewOutcome::Passed,
        "no_result" => ReviewOutcome::NoResult,
        other => {
            return Err(StorageError::corrupted(
                "Une issue de révision enregistrée est invalide.",
                format!("L’issue de révision « {other} » n’est pas reconnue."),
            ));
        }
    })
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewEvent {
    pub id: String,
    pub card_id: String,
    pub shown_at: String,
    pub answered_at: Option<String>,
    pub outcome: Option<String>,
    pub level_before: i64,
    pub level_after: Option<i64>,
    pub due_at_before: String,
    pub due_at_after: Option<String>,
}

fn read_state(
    card_id: String,
    level: i64,
    due: &str,
    reviewed: Option<&str>,
) -> StorageResult<CardReviewState> {
    Ok(CardReviewState {
        card_id,
        level: i32::try_from(level).map_err(|_| {
            StorageError::corrupted("Niveau de révision invalide.", level.to_string())
        })?,
        due_at_utc_ticks: to_ticks(parse_date(due)?),
        last_reviewed_at_utc_ticks: reviewed.map(parse_date).transpose()?.map(to_ticks),
    })
}

/// Port of `GetNextReviewCardId(packageIds, …)`, including package frequencies.
pub fn get_next_review_card_id(
    connection: &Connection,
    package_ids: &[String],
    percentages: Option<&BTreeMap<String, i32>>,
    last_card_id: Option<&str>,
    excluded_card_ids: &HashSet<String>,
    sample: f64,
) -> StorageResult<Option<String>> {
    if package_ids.iter().any(|id| id.trim().is_empty()) {
        return Err(StorageError::invalid(
            "Les identifiants de paquets ne peuvent pas être vides.",
        ));
    }
    let mut ids: Vec<&String> = Vec::new();
    for id in package_ids {
        if !ids.contains(&id) {
            ids.push(id);
        }
    }
    if ids.is_empty() {
        return Ok(None);
    }
    let placeholders = (1..=ids.len())
        .map(|index| format!("?{index}"))
        .collect::<Vec<_>>()
        .join(", ");
    let mut statement = connection.prepare(&format!(
        "SELECT state.card_id, state.level, state.due_at, state.last_reviewed_at, cards.package_id
         FROM card_review_state AS state
         INNER JOIN cards ON cards.id = state.card_id
         WHERE cards.is_active = 1 AND cards.package_id IN ({placeholders})"
    ))?;
    let rows = statement
        .query_map(params_from_iter(ids.iter()), |row| {
            Ok((
                row.get::<_, String>(0)?,
                row.get::<_, i64>(1)?,
                row.get::<_, String>(2)?,
                row.get::<_, Option<String>>(3)?,
                row.get::<_, String>(4)?,
            ))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    let mut states = Vec::with_capacity(rows.len());
    let mut packages = HashMap::with_capacity(rows.len());
    for (card_id, level, due, reviewed, package_id) in rows {
        packages.insert(card_id.clone(), package_id);
        states.push(read_state(card_id, level, &due, reviewed.as_deref())?);
    }
    let selected = match percentages {
        Some(values) if ids.iter().all(|id| values.contains_key(*id)) => {
            let values: HashMap<String, i32> = values
                .iter()
                .map(|(key, value)| (key.clone(), *value))
                .collect();
            select_next_card_by_package_frequency(
                &states,
                &packages,
                &values,
                sample,
                last_card_id,
                excluded_card_ids,
            )
        }
        _ => select_next_card(&states, last_card_id, excluded_card_ids, Some(&packages)),
    }
    .map_err(|error| {
        StorageError::invalid(format!("Sélection de la carte impossible : {error:?}"))
    })?;
    Ok(selected.map(|state| state.card_id.clone()))
}

pub fn start_review(
    connection: &mut Connection,
    card_id: &str,
    shown_at: DateTime<Utc>,
) -> StorageResult<ReviewEvent> {
    if uuid::Uuid::parse_str(card_id).is_err() {
        return Err(StorageError::invalid(
            "L’identifiant de carte doit être un UUID.",
        ));
    }
    let event_id = uuid::Uuid::new_v4().to_string();
    let transaction = connection.transaction()?;
    let (level, due): (i64, String) = transaction
        .query_row(
            "SELECT level, due_at FROM card_review_state WHERE card_id = ?1",
            [card_id],
            |row| Ok((row.get(0)?, row.get(1)?)),
        )
        .optional()?
        .ok_or_else(|| {
            StorageError::invalid(format!(
                "La carte « {card_id} » n’a pas d’état de révision."
            ))
        })?;
    let shown = format_date(shown_at);
    let due_before = format_date(parse_date(&due)?);
    transaction.execute(
        "INSERT INTO review_events (id, card_id, shown_at, answered_at, outcome, level_before, level_after, due_at_before, due_at_after)
         VALUES (?1, ?2, ?3, NULL, NULL, ?4, NULL, ?5, NULL)",
        params![event_id, card_id, shown, level, due_before],
    )?;
    transaction.commit()?;
    Ok(ReviewEvent {
        id: event_id,
        card_id: card_id.to_owned(),
        shown_at: shown,
        answered_at: None,
        outcome: None,
        level_before: level,
        level_after: None,
        due_at_before: due_before,
        due_at_after: None,
    })
}

/// Finalizes an open event and the card state atomically (`CompleteReview`).
pub fn complete_review(
    connection: &mut Connection,
    event_id: &str,
    answered_at: DateTime<Utc>,
    outcome: ReviewOutcome,
) -> StorageResult<ReviewEvent> {
    if uuid::Uuid::parse_str(event_id).is_err() {
        return Err(StorageError::invalid(
            "L’identifiant de sollicitation doit être un UUID.",
        ));
    }
    let transaction = connection.transaction()?;
    let row = transaction
        .query_row(
            "SELECT events.card_id, events.shown_at, events.answered_at, events.outcome, events.level_before,
                    events.due_at_before, state.level, state.due_at, state.last_reviewed_at
             FROM review_events AS events
             INNER JOIN card_review_state AS state ON state.card_id = events.card_id
             WHERE events.id = ?1",
            [event_id],
            |row| {
                Ok((
                    row.get::<_, String>(0)?,
                    row.get::<_, String>(1)?,
                    row.get::<_, Option<String>>(2)?,
                    row.get::<_, Option<String>>(3)?,
                    row.get::<_, i64>(4)?,
                    row.get::<_, String>(5)?,
                    row.get::<_, i64>(6)?,
                    row.get::<_, String>(7)?,
                    row.get::<_, Option<String>>(8)?,
                ))
            },
        )
        .optional()?
        .ok_or_else(|| StorageError::invalid(format!("La sollicitation « {event_id} » est introuvable.")))?;
    let (
        card_id,
        shown_at,
        answered,
        stored_outcome,
        level_before,
        due_before,
        level,
        due,
        reviewed,
    ) = row;
    if answered.is_some() || stored_outcome.is_some() {
        return Err(StorageError::invalid(format!(
            "La sollicitation « {event_id} » a déjà été finalisée."
        )));
    }
    let state = read_state(card_id.clone(), level, &due, reviewed.as_deref())?;
    let next = calculate_next_state(&state, outcome, to_ticks(answered_at)).map_err(|error| {
        StorageError::invalid(format!("Calcul de la révision impossible : {error:?}"))
    })?;
    let answered = format_date(answered_at);
    let due_after = format_date(from_ticks(next.due_at_utc_ticks)?);
    if next != state {
        let updated = transaction.execute(
            "UPDATE card_review_state SET level = ?1, due_at = ?2, last_reviewed_at = ?3 WHERE card_id = ?4",
            params![next.level, due_after, answered, card_id],
        )?;
        if updated != 1 {
            return Err(StorageError::invalid(format!(
                "L’état de révision de la carte « {card_id} » n’existe plus."
            )));
        }
    }
    let finalized = transaction.execute(
        "UPDATE review_events SET answered_at = ?1, outcome = ?2, level_after = ?3, due_at_after = ?4
         WHERE id = ?5 AND outcome IS NULL AND answered_at IS NULL",
        params![answered, outcome_to_database(outcome), next.level, due_after, event_id],
    )?;
    if finalized != 1 {
        return Err(StorageError::invalid(format!(
            "La sollicitation « {event_id} » ne peut pas être finalisée deux fois."
        )));
    }
    transaction.commit()?;
    Ok(ReviewEvent {
        id: event_id.to_owned(),
        card_id,
        shown_at: format_date(parse_date(&shown_at)?),
        answered_at: Some(answered),
        outcome: Some(outcome_to_database(outcome).to_owned()),
        level_before,
        level_after: Some(i64::from(next.level)),
        due_at_before: format_date(parse_date(&due_before)?),
        due_at_after: Some(due_after),
    })
}

/// Closes events left open by a crash as `no_result`, without changing card states.
pub fn recover_open_reviews(
    connection: &Connection,
    recovered_at: DateTime<Utc>,
) -> StorageResult<usize> {
    Ok(connection.execute(
        "UPDATE review_events
         SET answered_at = ?1, outcome = 'no_result', level_after = level_before, due_at_after = due_at_before
         WHERE outcome IS NULL AND answered_at IS NULL",
        [format_date(recovered_at)],
    )?)
}

pub fn get_review_events(
    connection: &Connection,
    package_id: Option<&str>,
) -> StorageResult<Vec<ReviewEvent>> {
    if package_id.is_some_and(|id| id.trim().is_empty()) {
        return Err(StorageError::invalid("Identifiant de paquet manquant."));
    }
    let mut statement = connection.prepare(
        "SELECT events.id, events.card_id, events.shown_at, events.answered_at, events.outcome,
                events.level_before, events.level_after, events.due_at_before, events.due_at_after
         FROM review_events AS events
         INNER JOIN cards ON cards.id = events.card_id
         WHERE (?1 IS NULL OR cards.package_id = ?1)
         ORDER BY events.shown_at, events.id",
    )?;
    let rows = statement
        .query_map([package_id], |row| {
            Ok((
                row.get::<_, String>(0)?,
                row.get::<_, String>(1)?,
                row.get::<_, String>(2)?,
                row.get::<_, Option<String>>(3)?,
                row.get::<_, Option<String>>(4)?,
                row.get::<_, i64>(5)?,
                row.get::<_, Option<i64>>(6)?,
                row.get::<_, String>(7)?,
                row.get::<_, Option<String>>(8)?,
            ))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    let normalize = |value: &str| parse_date(value).map(format_date);
    rows.into_iter()
        .map(
            |(id, card_id, shown, answered, outcome, before, after, due_before, due_after)| {
                if let Some(value) = &outcome {
                    outcome_from_database(value)?;
                }
                Ok(ReviewEvent {
                    id,
                    card_id,
                    shown_at: normalize(&shown)?,
                    answered_at: answered.as_deref().map(normalize).transpose()?,
                    outcome,
                    level_before: before,
                    level_after: after,
                    due_at_before: normalize(&due_before)?,
                    due_at_after: due_after.as_deref().map(normalize).transpose()?,
                })
            },
        )
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::storage::packages::tests::{database, insert_package};

    fn uuid_package(connection: &Connection, package: &str, count: usize) -> Vec<String> {
        insert_package(connection, package, package, 0);
        (0..count)
            .map(|position| {
                let id = uuid::Uuid::new_v4().to_string();
                connection
                    .execute(
                        "INSERT INTO cards (id, package_id, position, question, answer, created_at, uid)
                         VALUES (?1, ?2, ?3, 'Q', 'A', '2026-01-01T00:00:00.000Z', ?1)",
                        params![id, package, position as i64],
                    )
                    .unwrap();
                connection
                    .execute(
                        "INSERT INTO card_review_state (card_id, level, due_at) VALUES (?1, ?2, '2026-01-01T00:00:00.000Z')",
                        params![id, position as i64],
                    )
                    .unwrap();
                id
            })
            .collect()
    }

    #[test]
    fn ticks_round_trip_with_dotnet_epoch() {
        let date = parse_date("2026-11-06T08:08:33.413Z").unwrap();
        assert_eq!(from_ticks(to_ticks(date)).unwrap(), date);
        assert_eq!(to_ticks(DateTime::UNIX_EPOCH), UNIX_EPOCH_TICKS);
    }

    #[test]
    fn next_card_uses_lowest_level_and_respects_exclusions() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        let cards = uuid_package(&connection, "P1", 3);
        let ids = vec!["P1".to_owned()];
        assert_eq!(
            get_next_review_card_id(&connection, &ids, None, None, &HashSet::new(), 0.0).unwrap(),
            Some(cards[0].clone())
        );
        let excluded = HashSet::from([cards[0].clone()]);
        assert_eq!(
            get_next_review_card_id(&connection, &ids, None, None, &excluded, 0.0).unwrap(),
            Some(cards[1].clone())
        );
        assert_eq!(
            get_next_review_card_id(&connection, &[], None, None, &HashSet::new(), 0.0).unwrap(),
            None
        );
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn next_card_uses_package_frequencies_when_complete() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        let first = uuid_package(&connection, "P1", 1);
        let second = uuid_package(&connection, "P2", 1);
        let ids = vec!["P1".to_owned(), "P2".to_owned()];
        let percentages = BTreeMap::from([("P1".to_owned(), 20), ("P2".to_owned(), 80)]);
        let pick = |sample| {
            get_next_review_card_id(
                &connection,
                &ids,
                Some(&percentages),
                None,
                &HashSet::new(),
                sample,
            )
            .unwrap()
        };
        assert_eq!(pick(0.1), Some(first[0].clone()));
        assert_eq!(pick(0.5), Some(second[0].clone()));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn review_lifecycle_updates_state_once_and_recovery_keeps_state() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let cards = uuid_package(&connection, "P1", 2);
        let now = parse_date("2026-02-01T10:00:00.000Z").unwrap();
        let event = start_review(&mut connection, &cards[0], now).unwrap();
        let done = complete_review(&mut connection, &event.id, now, ReviewOutcome::Good).unwrap();
        assert_eq!(
            (done.level_after, done.due_at_after.as_deref()),
            (Some(1), Some("2026-02-01T11:00:00.000Z"))
        );
        assert!(complete_review(&mut connection, &event.id, now, ReviewOutcome::Easy).is_err());

        let open = start_review(&mut connection, &cards[1], now).unwrap();
        assert_eq!(recover_open_reviews(&connection, now).unwrap(), 1);
        let events = get_review_events(&connection, Some("P1")).unwrap();
        let recovered = events.iter().find(|item| item.id == open.id).unwrap();
        assert_eq!(recovered.outcome.as_deref(), Some("no_result"));
        assert_eq!(recovered.level_after, Some(1));
        let level: i64 = connection
            .query_row(
                "SELECT level FROM card_review_state WHERE card_id = ?1",
                [&cards[1]],
                |row| row.get(0),
            )
            .unwrap();
        assert_eq!(level, 1);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }
}
