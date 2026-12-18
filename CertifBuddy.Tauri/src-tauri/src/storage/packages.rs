use std::cmp::Ordering;

use chrono::Utc;
use rusqlite::{Connection, OptionalExtension, params};
use serde::Serialize;

use super::database::{StorageError, StorageResult};
use super::dates::{format_date, parse_date};
use super::settings::equal_percentages;

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct PackageRecord {
    pub id: String,
    pub name: String,
    pub created_at: String,
    pub updated_at: String,
    pub language: Option<String>,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct PackageSummary {
    pub package: PackageRecord,
    pub card_count: i64,
}

/// Approximates .NET `CurrentCultureIgnoreCase` ordering, then breaks ties by ordinal id.
pub fn compare_names(left: &str, right: &str) -> Ordering {
    fn key(value: &str) -> String {
        value
            .chars()
            .flat_map(char::to_lowercase)
            .map(|character| match character {
                'à' | 'â' | 'ä' | 'á' | 'ã' | 'å' => 'a',
                'ç' => 'c',
                'é' | 'è' | 'ê' | 'ë' => 'e',
                'î' | 'ï' | 'í' | 'ì' => 'i',
                'ô' | 'ö' | 'ó' | 'ò' | 'õ' => 'o',
                'ù' | 'û' | 'ü' | 'ú' => 'u',
                'ÿ' | 'ý' => 'y',
                'ñ' => 'n',
                other => other,
            })
            .collect()
    }
    key(left).cmp(&key(right)).then_with(|| left.cmp(right))
}

fn ordinal(left: &str, right: &str) -> Ordering {
    left.encode_utf16().cmp(right.encode_utf16())
}

fn read_package(
    row: &rusqlite::Row<'_>,
) -> rusqlite::Result<(String, String, String, String, Option<String>)> {
    Ok((
        row.get(0)?,
        row.get(1)?,
        row.get(2)?,
        row.get(3)?,
        row.get(4)?,
    ))
}

fn to_record(
    values: (String, String, String, String, Option<String>),
) -> StorageResult<PackageRecord> {
    let (id, name, created_at, updated_at, language) = values;
    Ok(PackageRecord {
        id,
        name,
        created_at: format_date(parse_date(&created_at)?),
        updated_at: format_date(parse_date(&updated_at)?),
        language,
    })
}

pub fn get_package_summaries(connection: &Connection) -> StorageResult<Vec<PackageSummary>> {
    let mut statement = connection.prepare(
        "SELECT packages.id, packages.name, packages.created_at, packages.updated_at,
                packages.language, SUM(CASE WHEN cards.is_active = 1 THEN 1 ELSE 0 END)
         FROM packages
         LEFT JOIN cards ON cards.package_id = packages.id
         GROUP BY packages.id, packages.name, packages.created_at, packages.updated_at, packages.language
         ORDER BY packages.created_at, packages.id",
    )?;
    let rows = statement
        .query_map([], |row| {
            Ok((
                read_package(row)?,
                row.get::<_, Option<i64>>(5)?.unwrap_or(0),
            ))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    let mut summaries = rows
        .into_iter()
        .map(|(package, card_count)| {
            Ok(PackageSummary {
                package: to_record(package)?,
                card_count,
            })
        })
        .collect::<StorageResult<Vec<_>>>()?;
    summaries.sort_by(|left, right| {
        compare_names(&left.package.name, &right.package.name)
            .then_with(|| ordinal(&left.package.id, &right.package.id))
    });
    Ok(summaries)
}

pub fn get_package(
    connection: &Connection,
    package_id: &str,
) -> StorageResult<Option<PackageRecord>> {
    connection
        .query_row(
            "SELECT id, name, created_at, updated_at, language FROM packages WHERE id = ?1",
            [package_id],
            read_package,
        )
        .optional()?
        .map(to_record)
        .transpose()
}

pub fn normalize_package_name(name: &str) -> StorageResult<String> {
    let normalized = name.trim();
    if !(1..=100).contains(&normalized.chars().count()) {
        return Err(StorageError::invalid(
            "Le nom du paquet doit contenir entre 1 et 100 caractères après suppression des espaces superflus.",
        ));
    }
    Ok(normalized.to_owned())
}

pub fn rename_package(
    connection: &Connection,
    package_id: &str,
    name: &str,
) -> StorageResult<bool> {
    if package_id.trim().is_empty() {
        return Err(StorageError::invalid("Identifiant de paquet manquant."));
    }
    let name = normalize_package_name(name)?;
    Ok(connection.execute(
        "UPDATE packages SET name = ?1, updated_at = ?2 WHERE id = ?3",
        params![name, format_date(Utc::now()), package_id],
    )? > 0)
}

/// Deletes a package and keeps the review selection consistent, exactly like v1.
pub fn delete_package(connection: &mut Connection, package_id: &str) -> StorageResult<bool> {
    if package_id.trim().is_empty() {
        return Err(StorageError::invalid("Identifiant de paquet manquant."));
    }
    let transaction = connection.transaction()?;
    let row: Option<(Option<String>, i32, Option<String>, i32, i32)> = transaction
        .query_row(
            "SELECT active_package_id, assistant_enabled, review_package_ids,
                    EXISTS (SELECT 1 FROM packages WHERE id = ?1),
                    review_package_percentages IS NOT NULL
             FROM app_settings WHERE id = 1",
            [package_id],
            |row| {
                Ok((
                    row.get(0)?,
                    row.get(1)?,
                    row.get(2)?,
                    row.get(3)?,
                    row.get(4)?,
                ))
            },
        )
        .optional()?;
    let Some((mut active_package_id, assistant_enabled, stored_ids, exists, has_percentages)) = row
    else {
        transaction.commit()?;
        return Ok(false);
    };
    if exists != 1 {
        transaction.commit()?;
        return Ok(false);
    }
    let corrupted = |detail: String| {
        StorageError::corrupted("La sélection des paquets à réviser est invalide.", detail)
    };
    let stored_ids = stored_ids
        .map(|json| {
            serde_json::from_str::<Vec<String>>(&json).map_err(|error| corrupted(error.to_string()))
        })
        .transpose()?;
    if let Some(ids) = &stored_ids {
        let distinct: std::collections::HashSet<_> = ids.iter().collect();
        if ids.iter().any(|id| id.trim().is_empty()) || distinct.len() != ids.len() {
            return Err(corrupted(
                "La liste des paquets contient des identifiants invalides.".into(),
            ));
        }
    }
    let previous = stored_ids.unwrap_or_else(|| active_package_id.iter().cloned().collect());
    let was_selected = previous.iter().any(|id| id == package_id);
    let remaining: Vec<String> = previous.into_iter().filter(|id| id != package_id).collect();
    if active_package_id.as_deref() == Some(package_id) {
        active_package_id = remaining.first().cloned();
    }
    let mut has_cards = false;
    for id in &remaining {
        let value: i32 = transaction.query_row(
            "SELECT EXISTS (SELECT 1 FROM cards WHERE package_id = ?1 AND is_active = 1)",
            [id],
            |row| row.get(0),
        )?;
        has_cards |= value == 1;
    }
    let percentages = if has_percentages == 0 || !was_selected || remaining.is_empty() {
        None
    } else {
        Some(serde_json::to_string(&equal_percentages(&remaining)?).expect("percentages serialize"))
    };
    transaction.execute(
        "UPDATE app_settings
         SET active_package_id = ?1,
             assistant_enabled = ?2,
             review_package_ids = ?3,
             review_package_percentages = CASE
                 WHEN review_package_percentages IS NOT NULL AND ?4 = 1 THEN ?5
                 ELSE review_package_percentages END
         WHERE id = 1",
        params![
            active_package_id,
            i32::from(assistant_enabled == 1 && has_cards),
            (!remaining.is_empty())
                .then(|| serde_json::to_string(&remaining).expect("ids serialize")),
            i32::from(was_selected),
            percentages,
        ],
    )?;
    let deleted = transaction.execute("DELETE FROM packages WHERE id = ?1", [package_id])? > 0;
    transaction.commit()?;
    Ok(deleted)
}

#[cfg(test)]
pub(crate) mod tests {
    use super::*;
    use crate::storage::database::LocalDatabase;
    use crate::storage::settings::{get_settings, save_settings};

    pub(crate) fn database() -> (LocalDatabase, std::path::PathBuf) {
        let directory =
            std::env::temp_dir().join(format!("certifbuddy-packages-{}", uuid::Uuid::new_v4()));
        let database = LocalDatabase::new(directory.join("certif-buddy.db"));
        database.initialize().unwrap();
        (database, directory)
    }

    pub(crate) fn insert_package(connection: &Connection, id: &str, name: &str, cards: usize) {
        connection
            .execute(
                "INSERT INTO packages (id, name, created_at, updated_at) VALUES (?1, ?2, '2026-01-01T00:00:00.000Z', '2026-01-01T00:00:00.000Z')",
                params![id, name],
            )
            .unwrap();
        for position in 0..cards {
            let card_id = format!("{id}-{position}");
            connection
                .execute(
                    "INSERT INTO cards (id, package_id, position, question, answer, created_at, uid)
                     VALUES (?1, ?2, ?3, 'Q', 'A', '2026-01-01T00:00:00.000Z', ?1)",
                    params![card_id, id, position as i64],
                )
                .unwrap();
            connection
                .execute(
                    "INSERT INTO card_review_state (card_id, level, due_at) VALUES (?1, 0, '2026-01-01T00:00:00.000Z')",
                    [&card_id],
                )
                .unwrap();
        }
    }

    #[test]
    fn summaries_count_active_cards_and_sort_by_name() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        insert_package(&connection, "b", "Écologie", 2);
        insert_package(&connection, "a", "azure", 1);
        connection
            .execute("UPDATE cards SET is_active = 0 WHERE id = 'b-1'", [])
            .unwrap();
        let summaries = get_package_summaries(&connection).unwrap();
        let names: Vec<_> = summaries
            .iter()
            .map(|s| (s.package.name.as_str(), s.card_count))
            .collect();
        assert_eq!(names, vec![("azure", 1), ("Écologie", 1)]);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn rename_trims_and_validates_length() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        insert_package(&connection, "a", "A", 0);
        assert!(rename_package(&connection, "a", "  Nouveau  ").unwrap());
        assert_eq!(
            get_package(&connection, "a").unwrap().unwrap().name,
            "Nouveau"
        );
        assert!(rename_package(&connection, "a", "   ").is_err());
        assert!(rename_package(&connection, "a", &"x".repeat(101)).is_err());
        assert!(!rename_package(&connection, "missing", "Nom").unwrap());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn delete_updates_selection_percentages_and_assistant() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        insert_package(&connection, "a", "A", 1);
        insert_package(&connection, "b", "B", 0);
        insert_package(&connection, "c", "C", 1);
        let mut settings = get_settings(&connection).unwrap();
        settings.active_package_id = Some("a".into());
        settings.review_package_ids = Some(vec!["a".into(), "b".into(), "c".into()]);
        settings.review_package_percentages = Some(
            [
                ("a".to_owned(), 50),
                ("b".to_owned(), 25),
                ("c".to_owned(), 25),
            ]
            .into(),
        );
        settings.assistant_enabled = true;
        save_settings(&connection, &settings).unwrap();

        assert!(delete_package(&mut connection, "a").unwrap());
        let settings = get_settings(&connection).unwrap();
        assert_eq!(settings.active_package_id.as_deref(), Some("b"));
        assert_eq!(
            settings.review_package_ids,
            Some(vec!["b".into(), "c".into()])
        );
        assert_eq!(settings.review_package_percentages.unwrap()["b"], 50);
        assert!(settings.assistant_enabled);

        assert!(delete_package(&mut connection, "c").unwrap());
        let settings = get_settings(&connection).unwrap();
        assert!(!settings.assistant_enabled);
        assert!(!delete_package(&mut connection, "missing").unwrap());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }
}
