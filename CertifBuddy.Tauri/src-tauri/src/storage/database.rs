use std::path::{Path, PathBuf};

use rusqlite::{Connection, OpenFlags};
use serde::Serialize;

pub const CURRENT_SCHEMA_VERSION: i32 = 28;
const MAXIMUM_DIAGNOSTIC_LENGTH: usize = 200;
const REQUIRED_TABLES: [&str; 7] = [
    "app_settings",
    "card_choices",
    "card_review_state",
    "card_tags",
    "cards",
    "packages",
    "review_events",
];

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum StorageErrorKind {
    Unavailable,
    Corrupted,
    IncompatibleVersion,
    Invalid,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct StorageError {
    pub kind: StorageErrorKind,
    pub message: String,
    pub detail: Option<String>,
}

impl StorageError {
    pub fn new(kind: StorageErrorKind, message: impl Into<String>) -> Self {
        Self {
            kind,
            message: message.into(),
            detail: None,
        }
    }

    pub fn invalid(message: impl Into<String>) -> Self {
        Self::new(StorageErrorKind::Invalid, message)
    }

    pub fn corrupted(message: impl Into<String>, detail: impl Into<String>) -> Self {
        Self {
            kind: StorageErrorKind::Corrupted,
            message: message.into(),
            detail: Some(detail.into()),
        }
    }

    pub fn unavailable(message: impl Into<String>, detail: impl std::fmt::Display) -> Self {
        Self {
            kind: StorageErrorKind::Unavailable,
            message: message.into(),
            detail: Some(detail.to_string()),
        }
    }
}

impl std::fmt::Display for StorageError {
    fn fmt(&self, formatter: &mut std::fmt::Formatter<'_>) -> std::fmt::Result {
        match &self.detail {
            Some(detail) => write!(formatter, "{} ({detail})", self.message),
            None => formatter.write_str(&self.message),
        }
    }
}

impl From<rusqlite::Error> for StorageError {
    fn from(error: rusqlite::Error) -> Self {
        Self::unavailable("Une opération sur la base locale a échoué.", error)
    }
}

pub type StorageResult<T> = Result<T, StorageError>;

/// Returns the database shared with Certif Buddy v1 on Windows, and its
/// platform-conventional equivalent elsewhere.
pub fn default_database_path() -> StorageResult<PathBuf> {
    let base = if cfg!(windows) {
        std::env::var_os("LOCALAPPDATA").map(PathBuf::from)
    } else if cfg!(target_os = "macos") {
        std::env::var_os("HOME").map(|home| PathBuf::from(home).join("Library/Application Support"))
    } else {
        std::env::var_os("XDG_DATA_HOME")
            .map(PathBuf::from)
            .filter(|path| path.is_absolute())
            .or_else(|| {
                std::env::var_os("HOME").map(|home| PathBuf::from(home).join(".local/share"))
            })
    };
    base.filter(|path| !path.as_os_str().is_empty())
        .map(|path| path.join("CertifBuddy").join("certif-buddy.db"))
        .ok_or_else(|| {
            StorageError::invalid("Le dossier de données local de l’utilisateur est introuvable.")
        })
}

#[derive(Debug, Clone)]
pub struct LocalDatabase {
    path: PathBuf,
}

impl LocalDatabase {
    pub fn new(path: PathBuf) -> Self {
        Self { path }
    }

    pub fn path(&self) -> &Path {
        &self.path
    }

    /// Creates a schema-28 database when the file is absent, then verifies it.
    /// Older or newer schemas are refused: only Certif Buddy v1 migrates them.
    pub fn initialize(&self) -> StorageResult<()> {
        let directory = self.path.parent().ok_or_else(|| {
            StorageError::invalid("Le dossier de la base locale est introuvable.")
        })?;
        std::fs::create_dir_all(directory).map_err(|error| {
            StorageError::unavailable(
                format!(
                    "La base locale n’a pas pu être initialisée à « {} ».",
                    self.path.display()
                ),
                error,
            )
        })?;
        let connection =
            self.open_with(OpenFlags::SQLITE_OPEN_READ_WRITE | OpenFlags::SQLITE_OPEN_CREATE)?;
        verify_integrity(&connection)?;
        let version = read_schema_version(&connection)?;
        if version == 0 && is_empty(&connection)? {
            create_schema(&connection)?;
        } else if version > CURRENT_SCHEMA_VERSION {
            return Err(StorageError::new(
                StorageErrorKind::IncompatibleVersion,
                format!(
                    "La base utilise une version de schéma plus récente ({version}) que cette version de Certif Buddy ({CURRENT_SCHEMA_VERSION})."
                ),
            ));
        } else if version != CURRENT_SCHEMA_VERSION {
            return Err(StorageError::new(
                StorageErrorKind::IncompatibleVersion,
                format!(
                    "La base utilise la version de schéma {version} ; la version requise est {CURRENT_SCHEMA_VERSION}. Démarrez une fois Certif Buddy v1 pour la mettre à jour."
                ),
            ));
        }
        verify_schema(&connection)
    }

    /// Opens an existing database; it is never recreated if it disappears at runtime.
    pub fn open(&self) -> StorageResult<Connection> {
        self.open_with(OpenFlags::SQLITE_OPEN_READ_WRITE)
    }

    fn open_with(&self, flags: OpenFlags) -> StorageResult<Connection> {
        let connection = Connection::open_with_flags(
            &self.path,
            flags | OpenFlags::SQLITE_OPEN_NO_MUTEX | OpenFlags::SQLITE_OPEN_PRIVATE_CACHE,
        )
        .map_err(|error| {
            StorageError::unavailable(
                format!(
                    "La connexion à la base locale « {} » a échoué.",
                    self.path.display()
                ),
                error,
            )
        })?;
        connection.busy_timeout(std::time::Duration::from_secs(5))?;
        connection.execute_batch("PRAGMA foreign_keys = ON;")?;
        let enabled: i32 = connection.query_row("PRAGMA foreign_keys;", [], |row| row.get(0))?;
        if enabled != 1 {
            return Err(StorageError::unavailable(
                "SQLite n’a pas activé les clés étrangères pour cette connexion.",
                "PRAGMA foreign_keys",
            ));
        }
        Ok(connection)
    }
}

fn is_empty(connection: &Connection) -> StorageResult<bool> {
    let count: i64 = connection.query_row(
        "SELECT COUNT(*) FROM sqlite_master WHERE name NOT LIKE 'sqlite_%'",
        [],
        |row| row.get(0),
    )?;
    Ok(count == 0)
}

fn read_schema_version(connection: &Connection) -> StorageResult<i32> {
    Ok(connection.query_row("PRAGMA user_version;", [], |row| row.get(0))?)
}

fn verify_integrity(connection: &Connection) -> StorageResult<()> {
    let result: String = connection.query_row("PRAGMA quick_check(1);", [], |row| row.get(0))?;
    if result == "ok" {
        return Ok(());
    }
    let diagnostic: String = result.chars().take(MAXIMUM_DIAGNOSTIC_LENGTH).collect();
    Err(StorageError::corrupted(
        "La vérification d’intégrité de la base locale a échoué ; la base n’a pas été modifiée.",
        format!("PRAGMA quick_check : {diagnostic}"),
    ))
}

fn verify_schema(connection: &Connection) -> StorageResult<()> {
    let mut statement = connection.prepare(
        "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'",
    )?;
    let existing = statement
        .query_map([], |row| row.get::<_, String>(0))?
        .collect::<Result<std::collections::HashSet<_>, _>>()?;
    let missing: Vec<_> = REQUIRED_TABLES
        .iter()
        .filter(|table| !existing.contains(**table))
        .copied()
        .collect();
    if !missing.is_empty() {
        return Err(StorageError::corrupted(
            "La structure de la base locale est incomplète ; la base n’a pas été modifiée.",
            format!("Tables absentes : {}.", missing.join(", ")),
        ));
    }
    let settings: i64 = connection.query_row(
        "SELECT COUNT(*) FROM app_settings WHERE id = 1",
        [],
        |row| row.get(0),
    )?;
    if settings != 1 {
        return Err(StorageError::corrupted(
            "La ligne de réglages de la base locale est absente ; la base n’a pas été modifiée.",
            "La ligne app_settings id = 1 est absente.",
        ));
    }
    Ok(())
}

// Exact final schema produced by the v1 migrations (version 28).
const SCHEMA_V28: &str = r#"
CREATE TABLE "packages" (
    id TEXT PRIMARY KEY NOT NULL COLLATE NOCASE,
    name TEXT NOT NULL CHECK (length(trim(name)) BETWEEN 1 AND 100),
    created_at TEXT NOT NULL,
    updated_at TEXT NOT NULL,
    library_source TEXT,
    language TEXT
);
CREATE TABLE "cards" (
    id TEXT PRIMARY KEY NOT NULL,
    package_id TEXT NOT NULL COLLATE NOCASE REFERENCES packages(id) ON DELETE CASCADE,
    position INTEGER NOT NULL CHECK (position >= 0),
    question TEXT NOT NULL,
    answer TEXT NOT NULL,
    explanation TEXT,
    language TEXT,
    created_at TEXT NOT NULL,
    type TEXT NOT NULL DEFAULT 'card' CHECK (type IN ('card', 'qcm')),
    image_data BLOB,
    answer_image_data BLOB,
    deck_content TEXT,
    uid TEXT NOT NULL COLLATE NOCASE,
    is_active INTEGER NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    CHECK (deck_content IS NOT NULL OR length(trim(question)) > 0 OR image_data IS NOT NULL),
    CHECK (deck_content IS NOT NULL OR length(trim(answer)) > 0),
    UNIQUE (package_id, position)
);
CREATE TABLE card_tags (
    card_id TEXT NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
    tag TEXT NOT NULL CHECK (length(trim(tag)) BETWEEN 1 AND 64),
    position INTEGER NOT NULL CHECK (position >= 0),
    PRIMARY KEY (card_id, tag)
);
CREATE TABLE card_choices (
    card_id TEXT NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
    position INTEGER NOT NULL CHECK (position >= 0),
    text TEXT NOT NULL CHECK (length(trim(text)) > 0),
    is_correct INTEGER NOT NULL CHECK (is_correct IN (0, 1)),
    PRIMARY KEY (card_id, position)
);
CREATE TABLE card_review_state (
    card_id TEXT PRIMARY KEY NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
    level INTEGER NOT NULL CHECK (level >= 0),
    due_at TEXT NOT NULL,
    last_reviewed_at TEXT
);
CREATE TABLE review_events (
    id TEXT PRIMARY KEY NOT NULL,
    card_id TEXT NOT NULL REFERENCES cards(id) ON DELETE CASCADE,
    shown_at TEXT NOT NULL,
    answered_at TEXT,
    outcome TEXT CHECK (
        outcome IS NULL OR outcome IN (
            'again', 'hard', 'good', 'easy', 'passed', 'no_result'
        )
    ),
    level_before INTEGER NOT NULL CHECK (level_before >= 0),
    level_after INTEGER CHECK (level_after >= 0),
    due_at_before TEXT NOT NULL,
    due_at_after TEXT,
    CHECK (
        (outcome IS NULL AND answered_at IS NULL
            AND level_after IS NULL AND due_at_after IS NULL)
        OR
        (outcome IS NOT NULL AND answered_at IS NOT NULL
            AND level_after IS NOT NULL AND due_at_after IS NOT NULL)
    )
);
CREATE TABLE "app_settings" (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    active_package_id TEXT REFERENCES packages(id) ON DELETE SET NULL,
    interval_seconds INTEGER NOT NULL DEFAULT 600
        CHECK (interval_seconds BETWEEN 60 AND 2147483640),
    assistant_enabled INTEGER NOT NULL DEFAULT 0
        CHECK (assistant_enabled IN (0, 1)),
    ui_language TEXT NOT NULL DEFAULT 'fr'
        CHECK (ui_language IN ('fr', 'en')),
    monitor_device_id TEXT,
    position_x REAL CHECK (position_x IS NULL OR position_x BETWEEN 0 AND 1),
    position_y REAL CHECK (position_y IS NULL OR position_y BETWEEN 0 AND 1),
    questions_per_series INTEGER NOT NULL DEFAULT 1
        CHECK (questions_per_series >= 1),
    avatar_preset_id TEXT NOT NULL DEFAULT 'preset-owl'
        CHECK (avatar_preset_id IN ('preset-owl', 'preset-fox', 'preset-axolotl', 'preset-sun', 'preset-cat', 'preset-dog', 'preset-panda', 'preset-gibbon', 'preset-chameleon')),
    companion_wandering_enabled INTEGER NOT NULL DEFAULT 0
        CHECK (companion_wandering_enabled IN (0, 1)),
    use_fixed_schedule INTEGER NOT NULL DEFAULT 0
        CHECK (use_fixed_schedule IN (0, 1)),
    daily_review_slots TEXT,
    pause_during_teams_meetings INTEGER NOT NULL DEFAULT 1
        CHECK (pause_during_teams_meetings IN (0, 1)),
    review_snooze_minutes INTEGER NOT NULL DEFAULT 5
        CHECK (review_snooze_minutes BETWEEN 1 AND 120),
    review_package_ids TEXT,
    launch_at_startup INTEGER NOT NULL DEFAULT 1
        CHECK (launch_at_startup IN (0, 1)),
    ui_theme TEXT NOT NULL DEFAULT 'system'
        CHECK (ui_theme IN ('system', 'light', 'dark'))
, review_package_percentages TEXT, avatar_size_percent INTEGER NOT NULL
    DEFAULT 100 CHECK (avatar_size_percent BETWEEN 50 AND 200), bubble_size_percent INTEGER NOT NULL
    DEFAULT 100 CHECK (bubble_size_percent BETWEEN 50 AND 200), auto_hide_companion_after_series INTEGER NOT NULL
    DEFAULT 0 CHECK (auto_hide_companion_after_series IN (0, 1)), manual_review_mode INTEGER NOT NULL
    DEFAULT 0 CHECK (manual_review_mode IN (0, 1, 2)));
INSERT INTO app_settings (id, active_package_id, interval_seconds, assistant_enabled, ui_language)
VALUES (1, NULL, 600, 0, 'fr');
CREATE TRIGGER prevent_app_settings_deletion
BEFORE DELETE ON app_settings
BEGIN
    SELECT RAISE(ABORT, 'app_settings is a required singleton row');
END;
CREATE INDEX ix_card_review_state_due_at ON card_review_state(due_at);
CREATE UNIQUE INDEX ix_cards_package_active_position ON cards(package_id, position) WHERE is_active = 1;
CREATE INDEX ix_cards_package_position ON cards(package_id, position);
CREATE UNIQUE INDEX ix_cards_package_uid ON cards(package_id, uid);
CREATE UNIQUE INDEX ix_packages_library_source ON packages(library_source) WHERE library_source IS NOT NULL;
CREATE INDEX ix_review_events_card_shown ON review_events(card_id, shown_at);
PRAGMA user_version = 28;
"#;

fn create_schema(connection: &Connection) -> StorageResult<()> {
    connection
        .execute_batch(&format!("BEGIN IMMEDIATE;{SCHEMA_V28}COMMIT;"))
        .map_err(|error| {
            let _ = connection.execute_batch("ROLLBACK;");
            StorageError::unavailable("La création de la base locale a échoué.", error)
        })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn temporary_path() -> PathBuf {
        std::env::temp_dir()
            .join(format!("certifbuddy-db-{}", uuid::Uuid::new_v4()))
            .join("certif-buddy.db")
    }

    #[test]
    fn initialize_creates_a_v28_database_with_default_settings() {
        let path = temporary_path();
        let database = LocalDatabase::new(path.clone());
        database.initialize().unwrap();
        database.initialize().unwrap();
        let connection = database.open().unwrap();
        assert_eq!(read_schema_version(&connection).unwrap(), 28);
        let (interval, language): (i64, String) = connection
            .query_row(
                "SELECT interval_seconds, ui_language FROM app_settings",
                [],
                |row| Ok((row.get(0)?, row.get(1)?)),
            )
            .unwrap();
        assert_eq!((interval, language.as_str()), (600, "fr"));
        assert!(connection.execute("DELETE FROM app_settings", []).is_err());
        drop(connection);
        std::fs::remove_dir_all(path.parent().unwrap()).unwrap();
    }

    #[test]
    fn initialize_refuses_other_schema_versions_without_changing_them() {
        let path = temporary_path();
        std::fs::create_dir_all(path.parent().unwrap()).unwrap();
        for version in [27, 29] {
            let connection = Connection::open(&path).unwrap();
            connection
                .execute_batch(&format!(
                    "CREATE TABLE IF NOT EXISTS t(x); PRAGMA user_version = {version};"
                ))
                .unwrap();
            drop(connection);
            let error = LocalDatabase::new(path.clone()).initialize().unwrap_err();
            assert_eq!(error.kind, StorageErrorKind::IncompatibleVersion);
            let connection = Connection::open(&path).unwrap();
            assert_eq!(read_schema_version(&connection).unwrap(), version);
        }
        std::fs::remove_dir_all(path.parent().unwrap()).unwrap();
    }

    #[test]
    fn open_does_not_recreate_a_missing_database() {
        let path = temporary_path();
        assert!(LocalDatabase::new(path.clone()).open().is_err());
        assert!(!path.exists());
    }
}
