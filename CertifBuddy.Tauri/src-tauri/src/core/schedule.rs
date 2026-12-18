use chrono::{DateTime, LocalResult, NaiveTime, TimeZone, Utc};

/// A validated daily slot: local time at minute precision and series size.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Slot {
    pub time: NaiveTime,
    pub questions: i64,
}

/// Port of `DailyReviewSchedule.Next`: first future slot, skipping nonexistent local
/// times and using the first occurrence of ambiguous ones.
pub fn next_slot<Z: TimeZone>(
    slots: &[Slot],
    now: DateTime<Utc>,
    zone: &Z,
) -> Option<(DateTime<Utc>, i64)> {
    if slots.is_empty() {
        return None;
    }
    let date = now.with_timezone(zone).date_naive();
    for day in 0..=3 {
        let date = date + chrono::Days::new(day);
        for slot in slots {
            let local = date.and_time(slot.time);
            let candidate = match zone.from_local_datetime(&local) {
                LocalResult::Single(value) => value,
                LocalResult::Ambiguous(first, _) => first,
                LocalResult::None => continue,
            }
            .with_timezone(&Utc);
            if candidate > now {
                return Some((candidate, slot.questions));
            }
        }
    }
    None
}

#[cfg(test)]
mod tests {
    use super::*;
    use chrono::FixedOffset;

    fn slot(hour: u32, minute: u32, questions: i64) -> Slot {
        Slot {
            time: NaiveTime::from_hms_opt(hour, minute, 0).unwrap(),
            questions,
        }
    }

    #[test]
    fn picks_first_future_slot_and_wraps_to_next_day() {
        let zone = FixedOffset::east_opt(3600).unwrap();
        let slots = [slot(9, 0, 1), slot(14, 30, 3)];
        let now = DateTime::parse_from_rfc3339("2026-03-10T08:00:00Z")
            .unwrap()
            .with_timezone(&Utc);
        let (at, questions) = next_slot(&slots, now, &zone).unwrap();
        assert_eq!(
            (at.to_rfc3339(), questions),
            ("2026-03-10T13:30:00+00:00".into(), 3)
        );
        let now = DateTime::parse_from_rfc3339("2026-03-10T13:30:00Z")
            .unwrap()
            .with_timezone(&Utc);
        let (at, questions) = next_slot(&slots, now, &zone).unwrap();
        assert_eq!(
            (at.to_rfc3339(), questions),
            ("2026-03-11T08:00:00+00:00".into(), 1)
        );
        assert!(next_slot(&[], now, &zone).is_none());
    }
}
