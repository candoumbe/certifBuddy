use chrono::{DateTime, NaiveDateTime, SecondsFormat, TimeZone, Utc};

use super::database::{StorageError, StorageResult};

/// Formats a date exactly like v1 (`yyyy-MM-ddTHH:mm:ss.fffZ`).
pub fn format_date(value: DateTime<Utc>) -> String {
    value.to_rfc3339_opts(SecondsFormat::Millis, true)
}

/// Parses a stored date; values without an offset are treated as UTC, as in v1.
pub fn parse_date(value: &str) -> StorageResult<DateTime<Utc>> {
    if let Ok(date) = DateTime::parse_from_rfc3339(value) {
        return Ok(date.with_timezone(&Utc));
    }
    for format in ["%Y-%m-%dT%H:%M:%S%.f", "%Y-%m-%d %H:%M:%S%.f"] {
        if let Ok(date) = NaiveDateTime::parse_from_str(value, format) {
            return Ok(Utc.from_utc_datetime(&date));
        }
    }
    Err(StorageError::corrupted(
        "Une date enregistrée dans la base locale est invalide.",
        value.chars().take(64).collect::<String>(),
    ))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dates_round_trip_with_v1_millisecond_format() {
        let stored = "2026-11-06T08:08:33.413Z";
        assert_eq!(format_date(parse_date(stored).unwrap()), stored);
        assert_eq!(
            format_date(parse_date("2026-11-06T09:08:33.413+01:00").unwrap()),
            stored
        );
        assert_eq!(
            format_date(parse_date("2026-11-06T08:08:33.413").unwrap()),
            stored
        );
        assert!(parse_date("not a date").is_err());
    }
}
