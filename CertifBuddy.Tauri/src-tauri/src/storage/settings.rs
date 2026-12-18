use std::collections::{BTreeMap, HashSet};

use chrono::NaiveTime;
use rusqlite::{Connection, OptionalExtension, params};
use serde::{Deserialize, Serialize};

use super::database::{StorageError, StorageResult};

pub const MINIMUM_DISPLAY_SIZE_PERCENT: i32 = 50;
pub const MAXIMUM_DISPLAY_SIZE_PERCENT: i32 = 200;
const MINIMUM_INTERVAL_SECONDS: i64 = 60;
const MAXIMUM_INTERVAL_SECONDS: i64 = (i32::MAX as i64 / 60) * 60;
pub const AVATAR_PRESET_IDS: [&str; 9] = [
    "preset-owl",
    "preset-fox",
    "preset-axolotl",
    "preset-sun",
    "preset-cat",
    "preset-dog",
    "preset-panda",
    "preset-gibbon",
    "preset-chameleon",
];

#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct DailyReviewSlot {
    /// Local time at minute precision, formatted `HH:MM`.
    pub time: String,
    pub questions: i64,
}

#[derive(Serialize, Deserialize)]
struct StoredSlot {
    #[serde(rename = "Time")]
    time: String,
    #[serde(rename = "Questions")]
    questions: i64,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub enum ManualReviewMode {
    OneQuestion,
    Series,
    Infinite,
}

impl ManualReviewMode {
    fn from_database(value: i32) -> Option<Self> {
        match value {
            0 => Some(Self::OneQuestion),
            1 => Some(Self::Series),
            2 => Some(Self::Infinite),
            _ => None,
        }
    }

    fn to_database(self) -> i32 {
        match self {
            Self::OneQuestion => 0,
            Self::Series => 1,
            Self::Infinite => 2,
        }
    }
}

#[derive(Debug, Clone, PartialEq, Serialize, Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct AppSettings {
    pub active_package_id: Option<String>,
    pub interval_seconds: i64,
    pub assistant_enabled: bool,
    pub ui_language: String,
    pub monitor_device_id: Option<String>,
    pub position_x: Option<f64>,
    pub position_y: Option<f64>,
    pub questions_per_series: i64,
    pub avatar_preset_id: String,
    pub companion_wandering_enabled: bool,
    pub use_fixed_schedule: bool,
    pub daily_review_slots: Option<Vec<DailyReviewSlot>>,
    pub pause_during_teams_meetings: bool,
    pub review_snooze_minutes: i64,
    pub review_package_ids: Option<Vec<String>>,
    pub launch_at_startup: bool,
    pub ui_theme: String,
    pub review_package_percentages: Option<BTreeMap<String, i32>>,
    pub avatar_size_percent: i32,
    pub bubble_size_percent: i32,
    pub auto_hide_companion_after_series: bool,
    pub click_review_mode: ManualReviewMode,
}

impl AppSettings {
    /// Effective review package selection, as v1 computes it.
    pub fn effective_review_package_ids(&self) -> Vec<String> {
        self.review_package_ids
            .clone()
            .unwrap_or_else(|| self.active_package_id.iter().cloned().collect())
    }
}

fn parse_slot_time(value: &str) -> Option<NaiveTime> {
    NaiveTime::parse_from_str(value, "%H:%M:%S")
        .or_else(|_| NaiveTime::parse_from_str(value, "%H:%M"))
        .ok()
}

/// Validates and sorts slots like `DailyReviewSchedule.Validate`.
pub fn validate_slots(
    slots: &[DailyReviewSlot],
    enabled: bool,
) -> StorageResult<Vec<DailyReviewSlot>> {
    let invalid = || {
        StorageError::invalid(
            "Les horaires doivent être uniques, à la minute, avec un nombre de questions positif.",
        )
    };
    if enabled && slots.is_empty() {
        return Err(invalid());
    }
    let mut seen = HashSet::new();
    let mut parsed = Vec::with_capacity(slots.len());
    for slot in slots {
        let time = parse_slot_time(&slot.time).ok_or_else(invalid)?;
        if slot.questions < 1
            || chrono::Timelike::second(&time) != 0
            || chrono::Timelike::nanosecond(&time) != 0
            || !seen.insert(time)
        {
            return Err(invalid());
        }
        parsed.push((time, slot.questions));
    }
    parsed.sort_by_key(|(time, _)| *time);
    Ok(parsed
        .into_iter()
        .map(|(time, questions)| DailyReviewSlot {
            time: time.format("%H:%M").to_string(),
            questions,
        })
        .collect())
}

/// Same rules as `PackageReviewFrequency.Validate`.
pub fn validate_percentages(
    package_ids: &[String],
    percentages: Option<&BTreeMap<String, i32>>,
) -> StorageResult<()> {
    let Some(percentages) = percentages else {
        return Ok(());
    };
    let distinct: HashSet<_> = package_ids.iter().collect();
    if !(1..=100).contains(&package_ids.len())
        || package_ids.iter().any(|id| id.trim().is_empty())
        || distinct.len() != package_ids.len()
        || percentages.len() != package_ids.len()
        || package_ids.iter().any(|id| !percentages.contains_key(id))
        || percentages.values().any(|value| !(1..=100).contains(value))
        || percentages.values().sum::<i32>() != 100
    {
        return Err(StorageError::invalid(
            "Chaque paquet sélectionné doit avoir un pourcentage entre 1 et 100, pour un total de 100.",
        ));
    }
    Ok(())
}

/// Even distribution with remainders assigned in input order (`CreateEqual`).
pub fn equal_percentages(package_ids: &[String]) -> StorageResult<BTreeMap<String, i32>> {
    let distinct: HashSet<_> = package_ids.iter().collect();
    if !(1..=100).contains(&package_ids.len())
        || package_ids.iter().any(|id| id.trim().is_empty())
        || distinct.len() != package_ids.len()
    {
        return Err(StorageError::invalid(
            "Fournissez de 1 à 100 identifiants de paquets distincts.",
        ));
    }
    let count = package_ids.len() as i32;
    Ok(package_ids
        .iter()
        .enumerate()
        .map(|(index, id)| {
            (
                id.clone(),
                100 / count + i32::from((index as i32) < 100 % count),
            )
        })
        .collect())
}

pub fn get_settings(connection: &Connection) -> StorageResult<AppSettings> {
    let row = connection
        .query_row(
            "SELECT active_package_id, interval_seconds, assistant_enabled,
                    ui_language, monitor_device_id, position_x, position_y,
                    questions_per_series, avatar_preset_id, companion_wandering_enabled,
                    use_fixed_schedule, daily_review_slots, pause_during_teams_meetings,
                    review_snooze_minutes, review_package_ids, launch_at_startup, ui_theme,
                    review_package_percentages, avatar_size_percent, bubble_size_percent,
                    auto_hide_companion_after_series, manual_review_mode
             FROM app_settings WHERE id = 1",
            [],
            |row| {
                Ok((
                    (
                        row.get::<_, Option<String>>(0)?,
                        row.get::<_, i64>(1)?,
                        row.get::<_, i32>(2)? == 1,
                        row.get::<_, String>(3)?,
                        row.get::<_, Option<String>>(4)?,
                        row.get::<_, Option<f64>>(5)?,
                        row.get::<_, Option<f64>>(6)?,
                        row.get::<_, i64>(7)?,
                        row.get::<_, String>(8)?,
                        row.get::<_, i32>(9)? == 1,
                        row.get::<_, i32>(10)? == 1,
                    ),
                    (
                        row.get::<_, Option<String>>(11)?,
                        row.get::<_, i32>(12)? == 1,
                        row.get::<_, i64>(13)?,
                        row.get::<_, Option<String>>(14)?,
                        row.get::<_, i32>(15)? == 1,
                        row.get::<_, String>(16)?,
                        row.get::<_, Option<String>>(17)?,
                        row.get::<_, i32>(18)?,
                        row.get::<_, i32>(19)?,
                        row.get::<_, i32>(20)? == 1,
                        row.get::<_, i32>(21)?,
                    ),
                ))
            },
        )
        .optional()?
        .ok_or_else(|| {
            StorageError::corrupted(
                "La ligne de configuration locale est absente.",
                "La ligne app_settings id = 1 est absente.",
            )
        })?;
    let (
        (
            active_package_id,
            interval_seconds,
            assistant_enabled,
            ui_language,
            monitor_device_id,
            position_x,
            position_y,
            questions_per_series,
            avatar_preset_id,
            companion_wandering_enabled,
            use_fixed_schedule,
        ),
        (
            slots_json,
            pause_during_teams_meetings,
            review_snooze_minutes,
            package_ids_json,
            launch_at_startup,
            ui_theme,
            percentages_json,
            avatar_size_percent,
            bubble_size_percent,
            auto_hide_companion_after_series,
            manual_review_mode,
        ),
    ) = row;

    let daily_review_slots = slots_json
        .map(|json| {
            let stored: Vec<StoredSlot> = serde_json::from_str(&json).map_err(|error| {
                StorageError::corrupted(
                    "Les horaires de révision enregistrés sont invalides.",
                    error.to_string(),
                )
            })?;
            let slots: Vec<_> = stored
                .into_iter()
                .map(|slot| DailyReviewSlot {
                    time: slot.time,
                    questions: slot.questions,
                })
                .collect();
            validate_slots(&slots, use_fixed_schedule).map_err(|error| {
                StorageError::corrupted(
                    "Les horaires de révision enregistrés sont invalides.",
                    error.message,
                )
            })
        })
        .transpose()?;
    if daily_review_slots.is_none() && use_fixed_schedule {
        return Err(StorageError::corrupted(
            "Les horaires de révision enregistrés sont invalides.",
            "Aucun horaire n’est défini.",
        ));
    }

    let corrupted_selection = |detail: String| {
        StorageError::corrupted("La sélection des paquets à réviser est invalide.", detail)
    };
    let mut review_package_ids = package_ids_json
        .map(|json| {
            serde_json::from_str::<Vec<String>>(&json)
                .map_err(|error| corrupted_selection(error.to_string()))
        })
        .transpose()?;
    if let Some(ids) = &review_package_ids {
        let distinct: HashSet<_> = ids.iter().collect();
        if ids.iter().any(|id| id.trim().is_empty()) || distinct.len() != ids.len() {
            return Err(corrupted_selection(
                "La liste des paquets contient des identifiants invalides.".into(),
            ));
        }
        if ids.len() == 1 && active_package_id.as_deref() == Some(ids[0].as_str()) {
            review_package_ids = None;
        }
    }

    let review_package_percentages = percentages_json
        .map(|json| {
            serde_json::from_str::<BTreeMap<String, i32>>(&json).map_err(|error| {
                StorageError::corrupted(
                    "La répartition des paquets enregistrée est invalide.",
                    error.to_string(),
                )
            })
        })
        .transpose()?;
    let effective_ids = review_package_ids
        .clone()
        .unwrap_or_else(|| active_package_id.iter().cloned().collect());
    validate_percentages(&effective_ids, review_package_percentages.as_ref()).map_err(|error| {
        StorageError::corrupted(
            "La répartition des paquets enregistrée est invalide.",
            error.message,
        )
    })?;

    let click_review_mode =
        ManualReviewMode::from_database(manual_review_mode).ok_or_else(|| {
            StorageError::corrupted(
                "Le mode de révision manuelle enregistré est invalide.",
                format!("Mode inconnu : {manual_review_mode}."),
            )
        })?;

    Ok(AppSettings {
        active_package_id,
        interval_seconds,
        assistant_enabled,
        ui_language,
        monitor_device_id,
        position_x,
        position_y,
        questions_per_series,
        avatar_preset_id,
        companion_wandering_enabled,
        use_fixed_schedule,
        daily_review_slots,
        pause_during_teams_meetings,
        review_snooze_minutes,
        review_package_ids,
        launch_at_startup,
        ui_theme,
        review_package_percentages,
        avatar_size_percent,
        bubble_size_percent,
        auto_hide_companion_after_series,
        click_review_mode,
    })
}

pub fn save_settings(connection: &Connection, settings: &AppSettings) -> StorageResult<()> {
    let display_range = MINIMUM_DISPLAY_SIZE_PERCENT..=MAXIMUM_DISPLAY_SIZE_PERCENT;
    if !display_range.contains(&settings.avatar_size_percent)
        || !display_range.contains(&settings.bubble_size_percent)
    {
        return Err(StorageError::invalid(
            "La taille de l'avatar et de la bulle doit être comprise entre 50 % et 200 %.",
        ));
    }
    let slots = settings
        .daily_review_slots
        .as_deref()
        .map(|slots| validate_slots(slots, settings.use_fixed_schedule))
        .transpose()
        .map_err(|_| StorageError::invalid("Les horaires de révision sont invalides."))?;
    if settings.use_fixed_schedule && slots.is_none() {
        return Err(StorageError::invalid(
            "Les horaires de révision sont invalides.",
        ));
    }
    if !(MINIMUM_INTERVAL_SECONDS..=MAXIMUM_INTERVAL_SECONDS).contains(&settings.interval_seconds)
        || settings.interval_seconds % 60 != 0
    {
        return Err(StorageError::invalid(
            "L’intervalle de sollicitation doit être un nombre entier de minutes supérieur ou égal à 1.",
        ));
    }
    if settings.questions_per_series < 1 {
        return Err(StorageError::invalid(
            "Le nombre de questions par série doit être un entier positif.",
        ));
    }
    if !(1..=120).contains(&settings.review_snooze_minutes) {
        return Err(StorageError::invalid(
            "Le délai de rappel doit être un nombre entier de minutes compris entre 1 et 120.",
        ));
    }
    if !AVATAR_PRESET_IDS.contains(&settings.avatar_preset_id.as_str()) {
        return Err(StorageError::invalid(format!(
            "Le preset avatar « {} » n’est pas approuvé.",
            settings.avatar_preset_id
        )));
    }
    if !matches!(settings.ui_theme.as_str(), "system" | "light" | "dark") {
        return Err(StorageError::invalid(format!(
            "Le thème « {} » n’est pas pris en charge.",
            settings.ui_theme
        )));
    }
    if !matches!(settings.ui_language.as_str(), "fr" | "en") {
        return Err(StorageError::invalid(
            "La langue de l’interface n’est pas prise en charge.",
        ));
    }
    if settings
        .position_x
        .is_some_and(|value| !(0.0..=1.0).contains(&value))
        || settings
            .position_y
            .is_some_and(|value| !(0.0..=1.0).contains(&value))
    {
        return Err(StorageError::invalid(
            "La position du compagnon doit être normalisée entre 0 et 1.",
        ));
    }

    let review_package_ids = settings.effective_review_package_ids();
    let distinct: HashSet<_> = review_package_ids.iter().collect();
    if review_package_ids.iter().any(|id| id.trim().is_empty())
        || distinct.len() != review_package_ids.len()
    {
        return Err(StorageError::invalid(
            "La sélection des paquets à réviser contient des identifiants invalides.",
        ));
    }
    let serialized_package_ids =
        if settings.review_package_ids.is_none() && settings.active_package_id.is_none() {
            None
        } else {
            Some(serde_json::to_string(&review_package_ids).expect("string list serializes"))
        };
    validate_percentages(
        &review_package_ids,
        settings.review_package_percentages.as_ref(),
    )
    .map_err(|_| StorageError::invalid("La répartition des paquets est invalide."))?;

    let mut has_cards = false;
    for package_id in &review_package_ids {
        let (exists, cards): (i32, i32) = connection.query_row(
            "SELECT EXISTS (SELECT 1 FROM packages WHERE id = ?1),
                    EXISTS (SELECT 1 FROM cards WHERE cards.package_id = ?1 AND cards.is_active = 1)",
            [package_id],
            |row| Ok((row.get(0)?, row.get(1)?)),
        )?;
        if exists != 1 {
            return Err(StorageError::invalid(
                "Un paquet sélectionné pour les révisions n’existe plus.",
            ));
        }
        has_cards |= cards == 1;
    }
    if settings.assistant_enabled && !has_cards {
        return Err(StorageError::invalid(
            "Sélectionnez au moins un paquet contenant des cartes avant d’activer l’assistant.",
        ));
    }

    let slots_json = slots.map(|slots| {
        let stored: Vec<_> = slots
            .into_iter()
            .map(|slot| StoredSlot {
                time: format!("{}:00", slot.time),
                questions: slot.questions,
            })
            .collect();
        serde_json::to_string(&stored).expect("slots serialize")
    });
    let percentages_json = settings
        .review_package_percentages
        .as_ref()
        .map(|values| serde_json::to_string(values).expect("percentages serialize"));

    connection.execute(
        "INSERT INTO app_settings (
            id, active_package_id, interval_seconds, assistant_enabled,
            ui_language, monitor_device_id, position_x, position_y,
            questions_per_series, avatar_preset_id, companion_wandering_enabled,
            use_fixed_schedule, daily_review_slots, pause_during_teams_meetings,
            review_snooze_minutes, review_package_ids, launch_at_startup, ui_theme,
            review_package_percentages, avatar_size_percent, bubble_size_percent,
            auto_hide_companion_after_series, manual_review_mode
        ) VALUES (1, ?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9, ?10, ?11, ?12, ?13, ?14, ?15, ?16, ?17, ?18, ?19, ?20, ?21, ?22)
        ON CONFLICT(id) DO UPDATE SET
            active_package_id = excluded.active_package_id,
            interval_seconds = excluded.interval_seconds,
            assistant_enabled = excluded.assistant_enabled,
            ui_language = excluded.ui_language,
            monitor_device_id = excluded.monitor_device_id,
            position_x = excluded.position_x,
            position_y = excluded.position_y,
            questions_per_series = excluded.questions_per_series,
            avatar_preset_id = excluded.avatar_preset_id,
            companion_wandering_enabled = excluded.companion_wandering_enabled,
            use_fixed_schedule = excluded.use_fixed_schedule,
            daily_review_slots = excluded.daily_review_slots,
            pause_during_teams_meetings = excluded.pause_during_teams_meetings,
            review_snooze_minutes = excluded.review_snooze_minutes,
            review_package_ids = excluded.review_package_ids,
            launch_at_startup = excluded.launch_at_startup,
            ui_theme = excluded.ui_theme,
            review_package_percentages = excluded.review_package_percentages,
            avatar_size_percent = excluded.avatar_size_percent,
            bubble_size_percent = excluded.bubble_size_percent,
            auto_hide_companion_after_series = excluded.auto_hide_companion_after_series,
            manual_review_mode = excluded.manual_review_mode",
        params![
            settings.active_package_id,
            settings.interval_seconds,
            i32::from(settings.assistant_enabled),
            settings.ui_language,
            settings.monitor_device_id,
            settings.position_x,
            settings.position_y,
            settings.questions_per_series,
            settings.avatar_preset_id,
            i32::from(settings.companion_wandering_enabled),
            i32::from(settings.use_fixed_schedule),
            slots_json,
            i32::from(settings.pause_during_teams_meetings),
            settings.review_snooze_minutes,
            serialized_package_ids,
            i32::from(settings.launch_at_startup),
            settings.ui_theme,
            percentages_json,
            settings.avatar_size_percent,
            settings.bubble_size_percent,
            i32::from(settings.auto_hide_companion_after_series),
            settings.click_review_mode.to_database(),
        ],
    )?;
    Ok(())
}

/// Persists only the companion monitor and its normalized position.
pub fn save_companion_position(
    connection: &Connection,
    monitor_device_id: &str,
    x: f64,
    y: f64,
) -> StorageResult<()> {
    if monitor_device_id.trim().is_empty()
        || !x.is_finite()
        || !y.is_finite()
        || !(0.0..=1.0).contains(&x)
        || !(0.0..=1.0).contains(&y)
    {
        return Err(StorageError::invalid(
            "La position du compagnon doit indiquer un moniteur et des coordonnées normalisées entre 0 et 1.",
        ));
    }
    connection.execute(
        "UPDATE app_settings SET monitor_device_id = ?1, position_x = ?2, position_y = ?3 WHERE id = 1",
        params![monitor_device_id, x, y],
    )?;
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::storage::database::LocalDatabase;

    fn database() -> (LocalDatabase, std::path::PathBuf) {
        let directory =
            std::env::temp_dir().join(format!("certifbuddy-settings-{}", uuid::Uuid::new_v4()));
        let database = LocalDatabase::new(directory.join("certif-buddy.db"));
        database.initialize().unwrap();
        (database, directory)
    }

    #[test]
    fn default_settings_match_v1_defaults() {
        let (database, directory) = database();
        let settings = get_settings(&database.open().unwrap()).unwrap();
        assert_eq!(settings.interval_seconds, 600);
        assert_eq!(settings.questions_per_series, 1);
        assert_eq!(settings.avatar_preset_id, "preset-owl");
        assert_eq!(settings.ui_theme, "system");
        assert_eq!(settings.review_snooze_minutes, 5);
        assert!(settings.launch_at_startup && settings.pause_during_teams_meetings);
        assert_eq!(settings.click_review_mode, ManualReviewMode::OneQuestion);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn slots_are_stored_in_the_v1_json_format_and_sorted() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        let mut settings = get_settings(&connection).unwrap();
        settings.use_fixed_schedule = true;
        settings.daily_review_slots = Some(vec![
            DailyReviewSlot {
                time: "14:30".into(),
                questions: 2,
            },
            DailyReviewSlot {
                time: "09:00".into(),
                questions: 1,
            },
        ]);
        save_settings(&connection, &settings).unwrap();
        let json: String = connection
            .query_row("SELECT daily_review_slots FROM app_settings", [], |row| {
                row.get(0)
            })
            .unwrap();
        assert_eq!(
            json,
            r#"[{"Time":"09:00:00","Questions":1},{"Time":"14:30:00","Questions":2}]"#
        );
        assert_eq!(
            get_settings(&connection)
                .unwrap()
                .daily_review_slots
                .unwrap()[0]
                .time,
            "09:00"
        );
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn invalid_settings_are_rejected_without_changes() {
        let (database, directory) = database();
        let connection = database.open().unwrap();
        let original = get_settings(&connection).unwrap();
        for change in [
            |s: &mut AppSettings| s.interval_seconds = 90,
            |s: &mut AppSettings| s.review_snooze_minutes = 121,
            |s: &mut AppSettings| s.avatar_size_percent = 49,
            |s: &mut AppSettings| s.avatar_preset_id = "preset-unknown".into(),
            |s: &mut AppSettings| s.assistant_enabled = true,
            |s: &mut AppSettings| {
                s.use_fixed_schedule = true;
                s.daily_review_slots = Some(vec![
                    DailyReviewSlot {
                        time: "09:00".into(),
                        questions: 1,
                    },
                    DailyReviewSlot {
                        time: "09:00".into(),
                        questions: 2,
                    },
                ]);
            },
        ] {
            let mut settings = original.clone();
            change(&mut settings);
            assert!(save_settings(&connection, &settings).is_err());
            assert_eq!(get_settings(&connection).unwrap(), original);
        }
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn equal_percentages_assign_remainders_in_order() {
        let ids = vec!["a".to_owned(), "b".to_owned(), "c".to_owned()];
        let values = equal_percentages(&ids).unwrap();
        assert_eq!((values["a"], values["b"], values["c"]), (34, 33, 33));
        validate_percentages(&ids, Some(&values)).unwrap();
        let mut wrong = values.clone();
        wrong.insert("a".into(), 33);
        assert!(validate_percentages(&ids, Some(&wrong)).is_err());
    }
}
