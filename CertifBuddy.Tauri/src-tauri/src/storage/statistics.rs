//! Statistics queries and aggregators (`LocalStore.Statistics`, `ReviewTimelineAggregator`,
//! `CardLevelTimeline`, `ReviewActivityAggregator`, `ReviewOutcomeDistributionAggregator`).

use std::collections::{HashMap, HashSet};

use chrono::{DateTime, Datelike, Days, Months, NaiveDate, TimeZone, Utc};
use rusqlite::{Connection, params};
use serde::{Serialize, Serializer};

use super::database::{StorageError, StorageResult};
use super::dates::{format_date, parse_date};
use super::reviews::{get_review_events, outcome_from_database};
use crate::review_scheduler::ReviewOutcome;

const DAILY_MAXIMUM_DAYS: i64 = 30;
const WEEKLY_MAXIMUM_DAYS: i64 = 180;
const ACTIVITY_WEEK_COUNT: u64 = 52;

fn serialize_date<S: Serializer>(date: &NaiveDate, serializer: S) -> Result<S::Ok, S::Error> {
    serializer.serialize_str(&date.format("%Y-%m-%d").to_string())
}

fn invalid_data(message: impl Into<String>) -> StorageError {
    StorageError::corrupted("Les statistiques locales n’ont pas pu être calculées.", message)
}

fn invalid_range() -> StorageError {
    StorageError::invalid("La date de début doit être antérieure ou égale à la date de fin.")
}

fn validate_package_id(package_id: Option<&str>) -> StorageResult<()> {
    if package_id.is_some_and(|id| id.trim().is_empty()) {
        return Err(StorageError::invalid("Identifiant de paquet manquant."));
    }
    Ok(())
}

fn local_date<Tz: TimeZone>(value: DateTime<Utc>, time_zone: &Tz) -> NaiveDate {
    value.with_timezone(time_zone).date_naive()
}

/// A recorded presentation with parsed dates and outcome (`ReviewEvent`).
#[derive(Debug, Clone, PartialEq)]
pub struct StatisticsEvent {
    pub id: String,
    pub card_id: String,
    pub shown_at: DateTime<Utc>,
    pub answered_at: Option<DateTime<Utc>>,
    pub outcome: Option<ReviewOutcome>,
    pub level_before: i64,
    pub level_after: Option<i64>,
}

/// Reads the review history of a package, or of all packages (`GetReviewEvents`).
pub fn get_statistics_events(
    connection: &Connection,
    package_id: Option<&str>,
) -> StorageResult<Vec<StatisticsEvent>> {
    get_review_events(connection, package_id)?
        .into_iter()
        .map(|event| {
            Ok(StatisticsEvent {
                shown_at: parse_date(&event.shown_at)?,
                answered_at: event.answered_at.as_deref().map(parse_date).transpose()?,
                outcome: event.outcome.as_deref().map(outcome_from_database).transpose()?,
                level_before: event.level_before,
                level_after: event.level_after,
                id: event.id,
                card_id: event.card_id,
            })
        })
        .collect()
}

#[derive(Debug, Clone, PartialEq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewStatistics {
    pub presented: i64,
    pub again: i64,
    pub hard: i64,
    pub good: i64,
    pub easy: i64,
    pub passed: i64,
    pub no_result: i64,
    pub cards_due: i64,
    pub next_due_at: Option<String>,
    pub average_review_level: Option<f64>,
}

/// Counts unseen cards separately, with levels five and above grouped together.
#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct PackageCardReviewDistribution {
    pub unseen: i64,
    pub level0: i64,
    pub level1: i64,
    pub level2: i64,
    pub level3: i64,
    pub level4: i64,
    pub level5_or_above: i64,
}

impl PackageCardReviewDistribution {
    pub fn from_counts(counts: [i64; 7]) -> Self {
        Self {
            unseen: counts[0],
            level0: counts[1],
            level1: counts[2],
            level2: counts[3],
            level3: counts[4],
            level4: counts[5],
            level5_or_above: counts[6],
        }
    }

    pub fn counts(&self) -> [i64; 7] {
        [
            self.unseen,
            self.level0,
            self.level1,
            self.level2,
            self.level3,
            self.level4,
            self.level5_or_above,
        ]
    }

    pub fn total(&self) -> i64 {
        self.counts().iter().sum()
    }

    /// Stacked curve heights, ordered from unseen cards through level five and above.
    pub fn cumulative_counts(&self) -> [i64; 7] {
        let mut counts = self.counts();
        for index in 1..counts.len() {
            counts[index] += counts[index - 1];
        }
        counts
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum ReviewTimelineGranularity {
    Daily,
    Weekly,
    Monthly,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewTimelinePeriod {
    #[serde(serialize_with = "serialize_date")]
    pub start_date: NaiveDate,
    #[serde(serialize_with = "serialize_date")]
    pub end_date: NaiveDate,
    pub presented: i64,
    pub again: i64,
    pub hard: i64,
    pub good: i64,
    pub easy: i64,
    pub passed: i64,
    pub no_result: i64,
    pub in_progress: i64,
}

#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewTimelineStatistics {
    pub granularity: ReviewTimelineGranularity,
    pub periods: Vec<ReviewTimelinePeriod>,
}

/// The card distribution at the end of one local calendar period.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CardLevelTimelinePeriod {
    #[serde(serialize_with = "serialize_date")]
    pub start_date: NaiveDate,
    #[serde(serialize_with = "serialize_date")]
    pub end_date: NaiveDate,
    pub distribution: PackageCardReviewDistribution,
}

/// A surviving card and its current review state for historical reconstruction.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct CardLevelTimelineCard {
    pub id: String,
    pub created_at: DateTime<Utc>,
    pub level: i64,
    pub seen: bool,
}

#[derive(Debug, Clone, Copy, Default, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ReviewOutcomeDistribution {
    pub again: i64,
    pub hard: i64,
    pub good: i64,
    pub easy: i64,
}

impl ReviewOutcomeDistribution {
    pub fn total(&self) -> i64 {
        self.again + self.hard + self.good + self.easy
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct DailyReviewActivity {
    pub date: NaiveDate,
    pub reviews: i64,
}

/// One heatmap cell: `level` indexes the five-step activity scale (0 = none).
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct StatisticsActivityDay {
    #[serde(serialize_with = "serialize_date")]
    pub date: NaiveDate,
    pub reviews: i64,
    pub level: u8,
}

fn natural_period_start(date: NaiveDate, granularity: ReviewTimelineGranularity) -> NaiveDate {
    match granularity {
        ReviewTimelineGranularity::Daily => date,
        ReviewTimelineGranularity::Weekly => {
            date - Days::new(u64::from(date.weekday().num_days_from_monday()))
        }
        ReviewTimelineGranularity::Monthly => date.with_day(1).expect("first day of month"),
    }
}

fn next_period_start(start: NaiveDate, granularity: ReviewTimelineGranularity) -> NaiveDate {
    match granularity {
        ReviewTimelineGranularity::Daily => start + Days::new(1),
        ReviewTimelineGranularity::Weekly => start + Days::new(7),
        ReviewTimelineGranularity::Monthly => start + Months::new(1),
    }
}

/// Groups presentations by local day, Monday week or calendar month (`ReviewTimelineAggregator`).
pub fn aggregate_review_timeline<Tz: TimeZone>(
    events: &[StatisticsEvent],
    start_date: NaiveDate,
    end_date: NaiveDate,
    time_zone: &Tz,
) -> StorageResult<ReviewTimelineStatistics> {
    if start_date > end_date {
        return Err(invalid_range());
    }
    let day_count = (end_date - start_date).num_days() + 1;
    let granularity = if day_count <= DAILY_MAXIMUM_DAYS {
        ReviewTimelineGranularity::Daily
    } else if day_count <= WEEKLY_MAXIMUM_DAYS {
        ReviewTimelineGranularity::Weekly
    } else {
        ReviewTimelineGranularity::Monthly
    };

    let mut periods = Vec::new();
    let mut indexes = HashMap::new();
    let mut natural_start = natural_period_start(start_date, granularity);
    while natural_start <= end_date {
        let natural_end_exclusive = next_period_start(natural_start, granularity);
        let natural_end = natural_end_exclusive - Days::new(1);
        indexes.insert(natural_start, periods.len());
        periods.push(ReviewTimelinePeriod {
            start_date: natural_start.max(start_date),
            end_date: natural_end.min(end_date),
            presented: 0,
            again: 0,
            hard: 0,
            good: 0,
            easy: 0,
            passed: 0,
            no_result: 0,
            in_progress: 0,
        });
        natural_start = natural_end_exclusive;
    }

    let mut event_ids = HashSet::new();
    for event in events {
        let date = local_date(event.shown_at, time_zone);
        if date < start_date || date > end_date {
            continue;
        }
        if event.id.trim().is_empty() {
            return Err(invalid_data("Un événement de révision n’a pas d’identifiant."));
        }
        if !event_ids.insert(event.id.as_str()) {
            return Err(invalid_data(format!(
                "L’événement de révision « {} » est présent plusieurs fois.",
                event.id
            )));
        }
        let period = &mut periods[indexes[&natural_period_start(date, granularity)]];
        period.presented += 1;
        match event.outcome {
            Some(ReviewOutcome::Again) => period.again += 1,
            Some(ReviewOutcome::Hard) => period.hard += 1,
            Some(ReviewOutcome::Good) => period.good += 1,
            Some(ReviewOutcome::Easy) => period.easy += 1,
            Some(ReviewOutcome::Passed) => period.passed += 1,
            Some(ReviewOutcome::NoResult) => period.no_result += 1,
            None => period.in_progress += 1,
        }
    }

    Ok(ReviewTimelineStatistics { granularity, periods })
}

/// Sums the four self-assessment outcomes (`ReviewOutcomeDistributionAggregator`).
pub fn aggregate_outcome_distribution(periods: &[ReviewTimelinePeriod]) -> ReviewOutcomeDistribution {
    periods.iter().fold(ReviewOutcomeDistribution::default(), |total, period| {
        ReviewOutcomeDistribution {
            again: total.again + period.again,
            hard: total.hard + period.hard,
            good: total.good + period.good,
            easy: total.easy + period.easy,
        }
    })
}

fn category_for_level(level: i64) -> usize {
    match level {
        0 => 1,
        level if level >= 5 => 6,
        level => level as usize + 1,
    }
}

/// Builds end-of-period snapshots, carrying previous levels across periods without reviews
/// (`CardLevelTimeline.Aggregate`).
pub fn aggregate_card_level_timeline<Tz: TimeZone>(
    cards: &[CardLevelTimelineCard],
    events: &[StatisticsEvent],
    start_date: NaiveDate,
    end_date: NaiveDate,
    time_zone: &Tz,
    now: DateTime<Utc>,
) -> StorageResult<Vec<CardLevelTimelinePeriod>> {
    let periods = aggregate_review_timeline(&[], start_date, end_date, time_zone)?.periods;
    let mut events_by_card: HashMap<&str, Vec<&StatisticsEvent>> = HashMap::new();
    for event in events {
        events_by_card.entry(event.card_id.as_str()).or_default().push(event);
    }
    // (instant, card, category, order): order breaks ties like v1's ThenBy(Order).
    let mut transitions: Vec<(DateTime<Utc>, &str, usize, u8)> = Vec::new();
    let mut ids = HashSet::new();
    for card in cards {
        if !ids.insert(card.id.as_str()) || card.level < 0 {
            return Err(invalid_data(
                "La source des niveaux contient une carte invalide ou dupliquée.",
            ));
        }
        let mut history = events_by_card.remove(card.id.as_str()).unwrap_or_default();
        history.sort_by_key(|event| event.shown_at);
        let initial_level = history.first().map_or(0, |event| event.level_before);
        let initial_category = if initial_level == 0 { 0 } else { category_for_level(initial_level) };
        transitions.push((card.created_at, card.id.as_str(), initial_category, 0));
        for review in history {
            if review.level_before < 0 || review.level_after.is_some_and(|level| level < 0) {
                return Err(invalid_data("L’historique contient un niveau invalide."));
            }
            transitions.push((review.shown_at, card.id.as_str(), category_for_level(review.level_before), 1));
            if let (Some(answered_at), Some(level_after)) = (review.answered_at, review.level_after) {
                transitions.push((answered_at, card.id.as_str(), category_for_level(level_after), 2));
            }
        }
        if card.created_at <= now {
            let category = if !card.seen && card.level == 0 { 0 } else { category_for_level(card.level) };
            transitions.push((now, card.id.as_str(), category, 3));
        }
    }

    transitions.retain(|transition| transition.0 <= now);
    transitions.sort_by(|left, right| left.0.cmp(&right.0).then(left.3.cmp(&right.3)));
    let mut categories: HashMap<&str, usize> = HashMap::new();
    let mut counts = [0_i64; 7];
    let mut cursor = 0;
    let mut result = Vec::with_capacity(periods.len());
    for period in periods {
        while cursor < transitions.len() && local_date(transitions[cursor].0, time_zone) <= period.end_date {
            let (_, card_id, category, _) = transitions[cursor];
            cursor += 1;
            if let Some(previous) = categories.insert(card_id, category) {
                counts[previous] -= 1;
            }
            counts[category] += 1;
        }
        result.push(CardLevelTimelinePeriod {
            start_date: period.start_date,
            end_date: period.end_date,
            distribution: PackageCardReviewDistribution::from_counts(counts),
        });
    }
    Ok(result)
}

/// Counts presentations per local day, including days without activity (`ReviewActivityAggregator`).
pub fn aggregate_review_activity<Tz: TimeZone>(
    events: &[StatisticsEvent],
    start_date: NaiveDate,
    end_date: NaiveDate,
    time_zone: &Tz,
) -> StorageResult<Vec<DailyReviewActivity>> {
    if start_date > end_date {
        return Err(invalid_range());
    }
    let mut counts: HashMap<NaiveDate, i64> = HashMap::new();
    let mut event_ids = HashSet::new();
    for event in events {
        let date = local_date(event.shown_at, time_zone);
        if date < start_date || date > end_date {
            continue;
        }
        if event.id.trim().is_empty() {
            return Err(invalid_data("Un événement de révision n’a pas d’identifiant."));
        }
        if !event_ids.insert(event.id.as_str()) {
            return Err(invalid_data(format!(
                "L’événement de révision « {} » est présent plusieurs fois.",
                event.id
            )));
        }
        *counts.entry(date).or_default() += 1;
    }
    Ok(start_date
        .iter_days()
        .take_while(|date| *date <= end_date)
        .map(|date| DailyReviewActivity { date, reviews: counts.get(&date).copied().unwrap_or(0) })
        .collect())
}

/// The 52 Monday-first weeks ending with the current week (`StatisticsActivityHeatmapData`).
pub fn activity_heatmap<Tz: TimeZone>(
    events: &[StatisticsEvent],
    today: NaiveDate,
    time_zone: &Tz,
) -> StorageResult<Vec<StatisticsActivityDay>> {
    let current_week_start = natural_period_start(today, ReviewTimelineGranularity::Weekly);
    let start_date = current_week_start - Days::new((ACTIVITY_WEEK_COUNT - 1) * 7);
    let end_date = start_date + Days::new(ACTIVITY_WEEK_COUNT * 7 - 1);
    let days = aggregate_review_activity(events, start_date, end_date, time_zone)?;
    let maximum = days.iter().map(|day| day.reviews).max().unwrap_or(0);
    Ok(days
        .into_iter()
        .map(|day| {
            let level = if day.reviews == 0 || maximum == 0 {
                0
            } else {
                ((day.reviews as f64 / maximum as f64 * 4.0).ceil() as i64).clamp(1, 4) as u8
            };
            StatisticsActivityDay { date: day.date, reviews: day.reviews, level }
        })
        .collect())
}

/// Current indicators over all dates (`GetReviewStatistics`).
pub fn get_review_statistics(
    connection: &Connection,
    package_id: Option<&str>,
    now: DateTime<Utc>,
) -> StorageResult<ReviewStatistics> {
    validate_package_id(package_id)?;
    let row = connection.query_row(
        "WITH selected_cards AS (
             SELECT cards.id, state.level, state.due_at, state.last_reviewed_at
             FROM cards
             INNER JOIN card_review_state AS state ON state.card_id = cards.id
             WHERE cards.is_active = 1
               AND (?1 IS NULL OR cards.package_id = ?1)
         ),
         selected_events AS (
             SELECT events.outcome
             FROM review_events AS events
             INNER JOIN cards ON cards.id = events.card_id
             WHERE (?1 IS NULL OR cards.package_id = ?1)
         )
         SELECT
             (SELECT COUNT(*) FROM selected_events),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'again'),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'hard'),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'good'),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'easy'),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'passed'),
             (SELECT COUNT(*) FROM selected_events WHERE outcome = 'no_result'),
             (SELECT COUNT(*)
              FROM selected_cards
              WHERE last_reviewed_at IS NULL OR due_at <= ?2),
             (SELECT MIN(due_at) FROM selected_cards WHERE due_at > ?2),
             (SELECT SUM(level) FROM selected_cards),
             (SELECT COUNT(*) FROM selected_cards)",
        params![package_id, format_date(now)],
        |row| {
            Ok((
                [
                    row.get::<_, i64>(0)?,
                    row.get::<_, i64>(1)?,
                    row.get::<_, i64>(2)?,
                    row.get::<_, i64>(3)?,
                    row.get::<_, i64>(4)?,
                    row.get::<_, i64>(5)?,
                    row.get::<_, i64>(6)?,
                    row.get::<_, i64>(7)?,
                ],
                row.get::<_, Option<String>>(8)?,
                row.get::<_, Option<i64>>(9)?,
                row.get::<_, i64>(10)?,
            ))
        },
    )?;
    let (counts, next_due_at, level_sum, card_count) = row;
    Ok(ReviewStatistics {
        presented: counts[0],
        again: counts[1],
        hard: counts[2],
        good: counts[3],
        easy: counts[4],
        passed: counts[5],
        no_result: counts[6],
        cards_due: counts[7],
        next_due_at: next_due_at.as_deref().map(parse_date).transpose()?.map(format_date),
        average_review_level: level_sum.map(|sum| sum as f64 / card_count as f64),
    })
}

/// Counts unseen level-zero cards separately, then groups the others by current level
/// (`GetPackageCardReviewDistribution`).
pub fn get_package_card_review_distribution(
    connection: &Connection,
    package_id: Option<&str>,
) -> StorageResult<PackageCardReviewDistribution> {
    validate_package_id(package_id)?;
    let counts = connection.query_row(
        "WITH selected_cards AS (
             SELECT cards.id, state.level,
                    (state.last_reviewed_at IS NOT NULL OR EXISTS (
                        SELECT 1 FROM review_events WHERE card_id = cards.id
                    )) AS has_been_seen
             FROM cards
             INNER JOIN card_review_state AS state ON state.card_id = cards.id
             WHERE cards.is_active = 1
               AND (?1 IS NULL OR cards.package_id = ?1)
         )
         SELECT
             COALESCE(SUM(CASE WHEN level = 0 AND NOT has_been_seen THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level = 0 AND has_been_seen THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level = 1 THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level = 2 THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level = 3 THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level = 4 THEN 1 ELSE 0 END), 0),
             COALESCE(SUM(CASE WHEN level >= 5 THEN 1 ELSE 0 END), 0)
         FROM selected_cards",
        [package_id],
        |row| {
            let mut counts = [0_i64; 7];
            for (index, count) in counts.iter_mut().enumerate() {
                *count = row.get(index)?;
            }
            Ok(counts)
        },
    )?;
    Ok(PackageCardReviewDistribution::from_counts(counts))
}

/// Presentations and outcomes per period (`GetReviewTimelineStatistics`).
pub fn get_review_timeline_statistics<Tz: TimeZone>(
    connection: &Connection,
    package_id: Option<&str>,
    start_date: NaiveDate,
    end_date: NaiveDate,
    time_zone: &Tz,
) -> StorageResult<ReviewTimelineStatistics> {
    validate_package_id(package_id)?;
    let events = get_statistics_events(connection, package_id)?;
    aggregate_review_timeline(&events, start_date, end_date, time_zone)
}

/// Reconstructs historical card levels for a package or all packages (`GetCardLevelTimeline`).
pub fn get_card_level_timeline<Tz: TimeZone>(
    connection: &Connection,
    package_id: Option<&str>,
    start_date: NaiveDate,
    end_date: NaiveDate,
    time_zone: &Tz,
    now: DateTime<Utc>,
) -> StorageResult<Vec<CardLevelTimelinePeriod>> {
    validate_package_id(package_id)?;
    let mut statement = connection.prepare(
        "SELECT cards.id, cards.created_at, state.level,
                (state.last_reviewed_at IS NOT NULL OR EXISTS (
                    SELECT 1 FROM review_events WHERE card_id = cards.id
                ))
         FROM cards
         INNER JOIN card_review_state AS state ON state.card_id = cards.id
         WHERE (?1 IS NULL OR cards.package_id = ?1)",
    )?;
    let rows = statement
        .query_map([package_id], |row| {
            Ok((
                row.get::<_, String>(0)?,
                row.get::<_, String>(1)?,
                row.get::<_, i64>(2)?,
                row.get::<_, i64>(3)?,
            ))
        })?
        .collect::<Result<Vec<_>, _>>()?;
    let cards = rows
        .into_iter()
        .map(|(id, created_at, level, seen)| {
            Ok(CardLevelTimelineCard { id, created_at: parse_date(&created_at)?, level, seen: seen != 0 })
        })
        .collect::<StorageResult<Vec<_>>>()?;
    let events = get_statistics_events(connection, package_id)?;
    aggregate_card_level_timeline(&cards, &events, start_date, end_date, time_zone, now)
}

#[cfg(test)]
mod tests {
    use chrono::{Duration, FixedOffset};

    use super::*;
    use crate::storage::packages::delete_package;
    use crate::storage::packages::tests::database;
    use crate::storage::reviews::{complete_review, start_review};

    fn utc(year: i32, month: u32, day: u32, hour: u32, minute: u32) -> DateTime<Utc> {
        Utc.with_ymd_and_hms(year, month, day, hour, minute, 0).unwrap()
    }

    fn date(year: i32, month: u32, day: u32) -> NaiveDate {
        NaiveDate::from_ymd_opt(year, month, day).unwrap()
    }

    fn distribution(counts: [i64; 7]) -> PackageCardReviewDistribution {
        PackageCardReviewDistribution::from_counts(counts)
    }

    fn timeline_event(id: &str, shown_at: DateTime<Utc>, outcome: Option<ReviewOutcome>) -> StatisticsEvent {
        StatisticsEvent {
            id: id.to_owned(),
            card_id: uuid::Uuid::new_v4().to_string(),
            shown_at,
            answered_at: outcome.map(|_| shown_at + Duration::minutes(1)),
            outcome,
            level_before: 0,
            level_after: None,
        }
    }

    fn level_review(id: &str, shown_at: DateTime<Utc>, before: i64, after: i64) -> StatisticsEvent {
        StatisticsEvent {
            id: id.to_owned(),
            card_id: "a".to_owned(),
            shown_at,
            answered_at: Some(shown_at + Duration::minutes(1)),
            outcome: Some(ReviewOutcome::Good),
            level_before: before,
            level_after: Some(after),
        }
    }

    fn card(id: &str, created_at: DateTime<Utc>, level: i64, seen: bool) -> CardLevelTimelineCard {
        CardLevelTimelineCard { id: id.to_owned(), created_at, level, seen }
    }

    // ----- ReviewTimelineAggregator -----

    #[test]
    fn timeline_selects_granularity_from_inclusive_day_count() {
        for (days, expected) in [
            (1, ReviewTimelineGranularity::Daily),
            (30, ReviewTimelineGranularity::Daily),
            (31, ReviewTimelineGranularity::Weekly),
            (180, ReviewTimelineGranularity::Weekly),
            (181, ReviewTimelineGranularity::Monthly),
        ] {
            let start = date(2026, 1, 1);
            let result = aggregate_review_timeline(&[], start, start + Days::new(days - 1), &Utc).unwrap();
            assert_eq!(result.granularity, expected);
            assert!(!result.periods.is_empty());
        }
    }

    #[test]
    fn timeline_uses_monday_weeks_and_clips_partial_weeks() {
        let events: Vec<_> = [
            ("before", utc(2026, 10, 6, 23, 59)),
            ("first-day", utc(2026, 10, 7, 0, 0)),
            ("first-week-end", utc(2026, 10, 11, 23, 59)),
            ("monday", utc(2026, 10, 12, 0, 0)),
            ("second-week-end", utc(2026, 10, 18, 23, 59)),
            ("last-monday", utc(2026, 10, 19, 0, 0)),
            ("third-week-end", utc(2026, 10, 25, 23, 59)),
            ("fourth-monday", utc(2026, 10, 26, 0, 0)),
            ("fourth-week-end", utc(2026, 11, 1, 23, 59)),
            ("final-monday", utc(2026, 11, 2, 0, 0)),
            ("last-day", utc(2026, 11, 6, 23, 59)),
            ("after", utc(2026, 11, 7, 0, 0)),
        ]
        .into_iter()
        .map(|(id, shown)| timeline_event(id, shown, None))
        .collect();
        let result = aggregate_review_timeline(&events, date(2026, 10, 7), date(2026, 11, 6), &Utc).unwrap();
        assert_eq!(result.granularity, ReviewTimelineGranularity::Weekly);
        let bounds: Vec<_> = result.periods.iter().map(|period| (period.start_date, period.end_date)).collect();
        assert_eq!(
            bounds,
            vec![
                (date(2026, 10, 7), date(2026, 10, 11)),
                (date(2026, 10, 12), date(2026, 10, 18)),
                (date(2026, 10, 19), date(2026, 10, 25)),
                (date(2026, 10, 26), date(2026, 11, 1)),
                (date(2026, 11, 2), date(2026, 11, 6)),
            ]
        );
        assert!(result.periods.iter().all(|period| period.presented == 2));
    }

    #[test]
    fn timeline_uses_calendar_months_and_clips_partial_months() {
        let events: Vec<_> = [
            ("before", utc(2026, 1, 19, 23, 59)),
            ("first-day", utc(2026, 1, 20, 0, 0)),
            ("january-end", utc(2026, 1, 31, 23, 59)),
            ("february-start", utc(2026, 2, 1, 0, 0)),
            ("june-end", utc(2026, 6, 30, 23, 59)),
            ("july-start", utc(2026, 7, 1, 0, 0)),
            ("last-day", utc(2026, 7, 19, 23, 59)),
            ("after", utc(2026, 7, 20, 0, 0)),
        ]
        .into_iter()
        .map(|(id, shown)| timeline_event(id, shown, None))
        .collect();
        let result = aggregate_review_timeline(&events, date(2026, 1, 20), date(2026, 7, 19), &Utc).unwrap();
        assert_eq!(result.granularity, ReviewTimelineGranularity::Monthly);
        assert_eq!(result.periods.len(), 7);
        assert_eq!((result.periods[0].start_date, result.periods[0].end_date), (date(2026, 1, 20), date(2026, 1, 31)));
        assert_eq!((result.periods[1].start_date, result.periods[1].end_date), (date(2026, 2, 1), date(2026, 2, 28)));
        assert_eq!((result.periods[6].start_date, result.periods[6].end_date), (date(2026, 7, 1), date(2026, 7, 19)));
        let presented: Vec<_> = result.periods.iter().map(|period| period.presented).collect();
        assert_eq!(presented, vec![2, 1, 0, 0, 0, 1, 2]);
    }

    #[test]
    fn timeline_counts_every_outcome_and_leaves_open_reviews_unclassified() {
        let shown = utc(2026, 10, 19, 9, 0);
        let events = vec![
            timeline_event("again", shown, Some(ReviewOutcome::Again)),
            timeline_event("hard", shown, Some(ReviewOutcome::Hard)),
            timeline_event("good", shown, Some(ReviewOutcome::Good)),
            timeline_event("easy", shown, Some(ReviewOutcome::Easy)),
            timeline_event("passed", shown, Some(ReviewOutcome::Passed)),
            timeline_event("no-result", shown, Some(ReviewOutcome::NoResult)),
            timeline_event("in-progress", shown, None),
            timeline_event("outside", utc(2026, 10, 20, 0, 0), Some(ReviewOutcome::Good)),
        ];
        let result = aggregate_review_timeline(&events, date(2026, 10, 19), date(2026, 10, 19), &Utc).unwrap();
        assert_eq!(result.periods.len(), 1);
        let period = &result.periods[0];
        assert_eq!(
            [period.presented, period.again, period.hard, period.good, period.easy, period.passed, period.no_result, period.in_progress],
            [7, 1, 1, 1, 1, 1, 1, 1]
        );
    }

    #[test]
    fn timeline_returns_zero_filled_periods_and_rejects_invalid_input() {
        let result = aggregate_review_timeline(&[], date(2026, 10, 19), date(2026, 10, 20), &Utc).unwrap();
        assert_eq!(result.periods.len(), 2);
        assert!(result.periods.iter().all(|period| period.presented == 0 && period.start_date == period.end_date));
        assert!(aggregate_review_timeline(&[], date(2026, 10, 20), date(2026, 10, 19), &Utc).is_err());
        let shown = utc(2026, 10, 19, 9, 0);
        let duplicates = vec![
            timeline_event("same-id", shown, Some(ReviewOutcome::Good)),
            timeline_event("same-id", shown + Duration::hours(1), Some(ReviewOutcome::Passed)),
        ];
        assert!(aggregate_review_timeline(&duplicates, date(2026, 10, 19), date(2026, 10, 19), &Utc).is_err());
        let blank = vec![timeline_event(" ", shown, Some(ReviewOutcome::Good))];
        assert!(aggregate_review_timeline(&blank, date(2026, 10, 19), date(2026, 10, 19), &Utc).is_err());
    }

    #[test]
    fn timeline_uses_local_dates() {
        let zone = FixedOffset::west_opt(5 * 3600).unwrap();
        let events = vec![
            timeline_event("before-range", utc(2026, 3, 8, 4, 59), None),
            timeline_event("start-midnight", utc(2026, 3, 8, 5, 0), None),
            timeline_event("day-end", utc(2026, 3, 9, 4, 59), None),
            timeline_event("next-day", utc(2026, 3, 9, 5, 0), None),
            timeline_event("after-range", utc(2026, 3, 10, 5, 0), None),
        ];
        let result = aggregate_review_timeline(&events, date(2026, 3, 8), date(2026, 3, 9), &zone).unwrap();
        assert_eq!(result.periods.iter().map(|period| period.presented).collect::<Vec<_>>(), vec![2, 1]);
    }

    // ----- ReviewOutcomeDistributionAggregator -----

    fn outcome_period(counts: [i64; 7]) -> ReviewTimelinePeriod {
        ReviewTimelinePeriod {
            start_date: date(2026, 10, 1),
            end_date: date(2026, 10, 1),
            presented: counts.iter().sum(),
            again: counts[0],
            hard: counts[1],
            good: counts[2],
            easy: counts[3],
            passed: counts[4],
            no_result: counts[5],
            in_progress: counts[6],
        }
    }

    #[test]
    fn outcome_distribution_sums_self_assessments_only() {
        let distribution = aggregate_outcome_distribution(&[
            outcome_period([1, 1, 2, 2, 3, 1, 1]),
            outcome_period([1, 2, 2, 3, 1, 2, 0]),
        ]);
        assert_eq!(distribution, ReviewOutcomeDistribution { again: 2, hard: 3, good: 4, easy: 5 });
        assert_eq!(distribution.total(), 14);
        let only_passes = aggregate_outcome_distribution(&[outcome_period([0, 0, 0, 0, 2, 3, 0])]);
        assert_eq!(only_passes.total(), 0);
    }

    // ----- CardLevelTimeline -----

    fn level_start() -> DateTime<Utc> {
        utc(2026, 11, 1, 10, 0)
    }

    #[test]
    fn level_timeline_carries_counts_and_moves_each_card_between_levels() {
        let start = level_start();
        let periods = aggregate_card_level_timeline(
            &[card("a", start, 0, true), card("b", start + Duration::days(1), 0, false)],
            &[level_review("first", start + Duration::days(1), 0, 2), level_review("second", start + Duration::days(3), 2, 0)],
            date(2026, 11, 1),
            date(2026, 11, 5),
            &Utc,
            start + Duration::days(4),
        )
        .unwrap();
        assert_eq!(periods[0].distribution, distribution([1, 0, 0, 0, 0, 0, 0]));
        assert_eq!(periods[1].distribution, distribution([1, 0, 0, 1, 0, 0, 0]));
        assert_eq!(periods[2].distribution, periods[1].distribution);
        assert_eq!(periods[3].distribution, distribution([1, 1, 0, 0, 0, 0, 0]));
        assert_eq!(periods[4].distribution, periods[3].distribution);
        assert_eq!(periods[1].distribution.cumulative_counts(), [1, 1, 1, 2, 2, 2, 2]);
    }

    #[test]
    fn level_timeline_uses_history_before_range_and_answer_date_in_local_time() {
        let start = level_start();
        let shown = start + Duration::hours(13);
        let mut review = level_review("review", shown, 0, 3);
        review.answered_at = Some(shown + Duration::hours(2));
        let zone = FixedOffset::west_opt(2 * 3600).unwrap();
        let cards = [card("a", start, 3, true)];
        let periods = aggregate_card_level_timeline(
            &cards, std::slice::from_ref(&review), date(2026, 11, 1), date(2026, 11, 3), &zone, start + Duration::days(3),
        )
        .unwrap();
        assert_eq!(periods[0].distribution.level3, 1, "The answer at 01:00 UTC belongs to the previous local day.");
        let narrowed = aggregate_card_level_timeline(
            &cards, &[review], date(2026, 11, 2), date(2026, 11, 3), &zone, start + Duration::days(3),
        )
        .unwrap();
        assert_eq!(periods[1].distribution, narrowed[0].distribution);
    }

    #[test]
    fn level_timeline_separates_presentation_from_assessment_and_reconciles_at_now() {
        let start = level_start();
        let mut review = level_review("review", start + Duration::days(1), 0, 0);
        review.answered_at = None;
        review.level_after = None;
        let periods = aggregate_card_level_timeline(
            &[card("a", start, 5, true)], &[review], date(2026, 11, 1), date(2026, 11, 3), &Utc, start + Duration::days(2),
        )
        .unwrap();
        assert_eq!(periods[0].distribution.unseen, 1);
        assert_eq!(periods[1].distribution.level0, 1);
        assert_eq!(periods[2].distribution.level5_or_above, 1);
    }

    #[test]
    fn level_timeline_groups_unbounded_levels_into_five_or_above() {
        let start = level_start();
        let periods = aggregate_card_level_timeline(
            &[card("a", start, 8, true)],
            &[level_review("review", start + Duration::days(1), 5, 7)],
            date(2026, 11, 1),
            date(2026, 11, 3),
            &Utc,
            start + Duration::days(2),
        )
        .unwrap();
        assert!(periods.iter().all(|period| period.distribution.level5_or_above == 1));
        assert_eq!(periods[2].distribution.cumulative_counts(), [0, 0, 0, 0, 0, 0, 1]);
    }

    #[test]
    fn level_timeline_does_not_invent_future_cards_and_rejects_invalid_input() {
        let start = level_start();
        let future = aggregate_card_level_timeline(
            &[card("a", start + Duration::days(5), 0, false)], &[], date(2026, 11, 1), date(2026, 11, 3), &Utc, start,
        )
        .unwrap();
        assert!(future.iter().all(|period| period.distribution.total() == 0));
        let empty = aggregate_card_level_timeline(&[], &[], date(2026, 11, 1), date(2026, 11, 3), &Utc, start).unwrap();
        assert_eq!(empty.len(), 3);
        assert!(aggregate_card_level_timeline(&[card("a", start, -1, false)], &[], date(2026, 11, 1), date(2026, 11, 3), &Utc, start).is_err());
        assert!(aggregate_card_level_timeline(&[], &[], date(2026, 11, 3), date(2026, 11, 1), &Utc, start).is_err());
    }

    #[test]
    fn level_timeline_counts_all_levels_bottom_to_top_and_matches_presentation_periods() {
        let start = level_start();
        let mut cards: Vec<_> = (0..6).map(|level| card(&format!("level-{level}"), start, level, true)).collect();
        cards.push(card("unseen", start, 0, false));
        let periods = aggregate_card_level_timeline(&cards, &[], date(2026, 11, 1), date(2026, 11, 1), &Utc, start).unwrap();
        assert_eq!(periods.len(), 1);
        assert_eq!(periods[0].distribution, distribution([1; 7]));
        assert_eq!(periods[0].distribution.cumulative_counts(), [1, 2, 3, 4, 5, 6, 7]);
        for days in [31, 181] {
            let from = date(2026, 1, 1);
            let to = from + Days::new(days - 1);
            let expected = aggregate_review_timeline(&[], from, to, &Utc).unwrap().periods;
            let actual = aggregate_card_level_timeline(&[], &[], from, to, &Utc, start).unwrap();
            assert_eq!(
                expected.iter().map(|period| (period.start_date, period.end_date)).collect::<Vec<_>>(),
                actual.iter().map(|period| (period.start_date, period.end_date)).collect::<Vec<_>>()
            );
        }
    }

    // ----- ReviewActivityAggregator and heatmap -----

    #[test]
    fn activity_uses_local_dates_and_every_day_in_order() {
        let zone = FixedOffset::east_opt(2 * 3600).unwrap();
        let events = vec![
            timeline_event("monday-a", utc(2026, 10, 19, 8, 0), None),
            timeline_event("monday-b", utc(2026, 10, 19, 9, 0), None),
            timeline_event("tuesday-local", utc(2026, 10, 19, 22, 0), None),
            timeline_event("sunday-local", utc(2026, 10, 25, 21, 59), None),
            timeline_event("before", utc(2026, 10, 18, 21, 59), None),
            timeline_event("after", utc(2026, 10, 25, 22, 0), None),
        ];
        let days = aggregate_review_activity(&events, date(2026, 10, 19), date(2026, 10, 25), &zone).unwrap();
        assert_eq!(days.len(), 7);
        assert_eq!((days[0].date, days[6].date), (date(2026, 10, 19), date(2026, 10, 25)));
        assert_eq!(days.iter().map(|day| day.reviews).collect::<Vec<_>>(), vec![2, 1, 0, 0, 0, 0, 1]);
        assert!(aggregate_review_activity(&[], date(2026, 10, 20), date(2026, 10, 19), &Utc).is_err());
        let duplicates = vec![
            timeline_event("duplicate", utc(2026, 10, 19, 8, 0), None),
            timeline_event("duplicate", utc(2026, 10, 19, 9, 0), None),
        ];
        assert!(aggregate_review_activity(&duplicates, date(2026, 10, 19), date(2026, 10, 19), &Utc).is_err());
    }

    #[test]
    fn heatmap_builds_52_monday_first_weeks_and_relative_levels() {
        let today = date(2026, 10, 21);
        let first = date(2025, 10, 27);
        let at_noon = |day: NaiveDate| Utc.from_utc_datetime(&day.and_hms_opt(12, 0, 0).unwrap());
        let events = vec![
            timeline_event("first", at_noon(first), None),
            timeline_event("today-a", at_noon(today), None),
            timeline_event("today-b", at_noon(today), None),
            timeline_event("outside", at_noon(first - Days::new(1)), None),
        ];
        let days = activity_heatmap(&events, today, &Utc).unwrap();
        assert_eq!(days.len(), 364);
        assert_eq!(days[0].date, first);
        assert_eq!(days[0].date.weekday(), chrono::Weekday::Mon);
        assert_eq!(days[363].date, date(2026, 10, 25));
        assert_eq!((days[0].reviews, days[0].level), (1, 2));
        assert_eq!(days[1].level, 0);
        let current = days.iter().find(|day| day.date == today).unwrap();
        assert_eq!((current.reviews, current.level), (2, 4));
    }

    // ----- LocalStore statistics -----

    fn insert_package(connection: &Connection, package: &str, count: usize, created_at: DateTime<Utc>) -> Vec<String> {
        let created = format_date(created_at);
        connection
            .execute(
                "INSERT INTO packages (id, name, created_at, updated_at) VALUES (?1, ?1, ?2, ?2)",
                params![package, created],
            )
            .unwrap();
        (0..count)
            .map(|position| {
                let id = uuid::Uuid::new_v4().to_string();
                connection
                    .execute(
                        "INSERT INTO cards (id, package_id, position, question, answer, created_at, uid)
                         VALUES (?1, ?2, ?3, 'Q', 'A', ?4, ?1)",
                        params![id, package, position as i64, created],
                    )
                    .unwrap();
                connection
                    .execute(
                        "INSERT INTO card_review_state (card_id, level, due_at) VALUES (?1, 0, ?2)",
                        params![id, created],
                    )
                    .unwrap();
                id
            })
            .collect()
    }

    fn review(connection: &mut Connection, card_id: &str, shown_at: DateTime<Utc>, answered_at: DateTime<Utc>, outcome: ReviewOutcome) {
        let event = start_review(connection, card_id, shown_at).unwrap();
        complete_review(connection, &event.id, answered_at, outcome).unwrap();
    }

    fn complete_reviews(connection: &mut Connection, card_id: &str, start: DateTime<Utc>, outcomes: &str) {
        for (index, code) in outcomes.chars().enumerate() {
            let outcome = match code {
                'G' => ReviewOutcome::Good,
                'E' => ReviewOutcome::Easy,
                'H' => ReviewOutcome::Hard,
                'A' => ReviewOutcome::Again,
                'P' => ReviewOutcome::Passed,
                'N' => ReviewOutcome::NoResult,
                _ => unreachable!(),
            };
            let shown = start + Duration::minutes(index as i64 * 2);
            review(connection, card_id, shown, shown + Duration::minutes(1), outcome);
        }
    }

    fn set_state(connection: &Connection, card_id: &str, level: i64, due_at: DateTime<Utc>, reviewed_at: Option<DateTime<Utc>>) {
        connection
            .execute(
                "UPDATE card_review_state SET level = ?2, due_at = ?3, last_reviewed_at = ?4 WHERE card_id = ?1",
                params![card_id, level, format_date(due_at), reviewed_at.map(format_date)],
            )
            .unwrap();
    }

    fn statistics(counts: [i64; 8], next_due_at: Option<DateTime<Utc>>, average: Option<f64>) -> ReviewStatistics {
        ReviewStatistics {
            presented: counts[0],
            again: counts[1],
            hard: counts[2],
            good: counts[3],
            easy: counts[4],
            passed: counts[5],
            no_result: counts[6],
            cards_due: counts[7],
            next_due_at: next_due_at.map(format_date),
            average_review_level: average,
        }
    }

    fn assert_statistics(actual: ReviewStatistics, expected: ReviewStatistics) {
        let close = match (actual.average_review_level, expected.average_review_level) {
            (Some(left), Some(right)) => (left - right).abs() < 1e-12,
            (left, right) => left == right,
        };
        assert!(close, "average {:?} != {:?}", actual.average_review_level, expected.average_review_level);
        assert_eq!(
            ReviewStatistics { average_review_level: None, ..actual },
            ReviewStatistics { average_review_level: None, ..expected }
        );
    }

    #[test]
    fn review_statistics_returns_exact_package_counts_and_states() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 10, 19, 10, 0);
        let cards = insert_package(&connection, "P", 7, now - Duration::days(1));
        let outcomes = [
            ReviewOutcome::Again,
            ReviewOutcome::Hard,
            ReviewOutcome::Good,
            ReviewOutcome::Easy,
            ReviewOutcome::Passed,
            ReviewOutcome::NoResult,
        ];
        let answers = [now - Duration::minutes(2), now - Duration::minutes(1), now, now, now, now];
        for (index, outcome) in outcomes.into_iter().enumerate() {
            review(&mut connection, &cards[index], now - Duration::minutes(10 - index as i64), answers[index], outcome);
        }
        connection
            .execute(
                "UPDATE card_review_state SET due_at = ?2 WHERE card_id = ?1",
                params![cards[6], format_date(now + Duration::days(1))],
            )
            .unwrap();
        assert_statistics(
            get_review_statistics(&connection, Some("P"), now).unwrap(),
            statistics([6, 1, 1, 1, 1, 1, 1, 4], Some(now + Duration::minutes(7)), Some(3.0 / 7.0)),
        );
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn review_statistics_global_scope_and_empty_store() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 10, 19, 10, 0);
        assert_statistics(get_review_statistics(&connection, None, now).unwrap(), statistics([0; 8], None, None));
        let first = insert_package(&connection, "P1", 2, now - Duration::days(1));
        let second = insert_package(&connection, "P2", 2, now - Duration::days(2));
        review(&mut connection, &first[0], now - Duration::minutes(10), now, ReviewOutcome::Good);
        set_state(&connection, &second[0], 5, now + Duration::hours(2), Some(now - Duration::hours(1)));
        set_state(&connection, &second[1], 3, now - Duration::hours(1), Some(now - Duration::days(1)));
        assert_statistics(
            get_review_statistics(&connection, None, now).unwrap(),
            statistics([1, 0, 0, 1, 0, 0, 0, 2], Some(now + Duration::hours(1)), Some(2.25)),
        );
        assert_statistics(
            get_review_statistics(&connection, Some("P2"), now).unwrap(),
            statistics([0, 0, 0, 0, 0, 0, 0, 1], Some(now + Duration::hours(2)), Some(4.0)),
        );
        assert!(get_review_statistics(&connection, Some("  "), now).is_err());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn review_statistics_reflect_open_reviews_and_deletions() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 10, 19, 10, 0);
        let cards = insert_package(&connection, "P", 2, now - Duration::days(1));
        let open = start_review(&mut connection, &cards[0], now - Duration::minutes(1)).unwrap();
        assert_statistics(
            get_review_statistics(&connection, Some("P"), now).unwrap(),
            statistics([1, 0, 0, 0, 0, 0, 0, 2], None, Some(0.0)),
        );
        complete_review(&mut connection, &open.id, now, ReviewOutcome::Good).unwrap();
        assert_statistics(
            get_review_statistics(&connection, Some("P"), now).unwrap(),
            statistics([1, 0, 0, 1, 0, 0, 0, 1], Some(now + Duration::hours(1)), Some(0.5)),
        );
        connection.execute("DELETE FROM cards WHERE id = ?1", [&cards[0]]).unwrap();
        assert_statistics(
            get_review_statistics(&connection, Some("P"), now).unwrap(),
            statistics([0, 0, 0, 0, 0, 0, 0, 1], None, Some(0.0)),
        );
        assert!(delete_package(&mut connection, "P").unwrap());
        assert_statistics(get_review_statistics(&connection, None, now).unwrap(), statistics([0; 8], None, None));
        assert_statistics(get_review_statistics(&connection, Some("P"), now).unwrap(), statistics([0; 8], None, None));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn card_distribution_classifies_cards_and_honors_scope() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 10, 19, 10, 0);
        assert_eq!(get_package_card_review_distribution(&connection, None).unwrap(), distribution([0; 7]));
        let first = insert_package(&connection, "P1", 4, now - Duration::days(2));
        let second = insert_package(&connection, "P2", 1, now - Duration::days(2));
        set_state(&connection, &first[1], 0, now, Some(now - Duration::days(1)));
        complete_reviews(&mut connection, &first[2], now - Duration::days(1), "GGGG");
        set_state(&connection, &second[0], 0, now - Duration::hours(1), Some(now - Duration::days(1)));
        assert_eq!(get_package_card_review_distribution(&connection, Some("P1")).unwrap(), distribution([2, 1, 0, 0, 0, 1, 0]));
        assert_eq!(get_package_card_review_distribution(&connection, None).unwrap(), distribution([2, 2, 0, 0, 0, 1, 0]));
        connection.execute("UPDATE card_review_state SET level = 9 WHERE card_id = ?1", [&first[0]]).unwrap();
        connection.execute("UPDATE card_review_state SET level = 5 WHERE card_id = ?1", [&first[3]]).unwrap();
        assert_eq!(get_package_card_review_distribution(&connection, Some("P1")).unwrap().level5_or_above, 2);
        assert!(get_package_card_review_distribution(&connection, Some("")).is_err());
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn card_distribution_uses_exact_current_level_and_ignores_unanswered_reviews() {
        for (outcomes, expected_level) in [
            ("", -1), ("G", 1), ("GG", 2), ("GGG", 3), ("GGGG", 4), ("GGGGG", 5), ("E", 2), ("GE", 3),
            ("EE", 4), ("EEE", 5), ("EEEE", 5), ("H", 0), ("A", 0), ("P", 0), ("N", 0), ("GHHH", 1),
            ("GGGHPN", 3), ("GHGPGNG", 4), ("GGGAG", 1), ("GGGAGGGG", 4), ("GGGGAG", 1), ("GGGGAGGGG", 4),
        ] {
            let (database, directory) = database();
            let mut connection = database.open().unwrap();
            let now = utc(2026, 10, 19, 10, 0);
            let cards = insert_package(&connection, "P", 1, now - Duration::days(1));
            complete_reviews(&mut connection, &cards[0], now, outcomes);
            let mut counts = [0; 7];
            counts[(expected_level + 1) as usize] = 1;
            assert_eq!(get_package_card_review_distribution(&connection, Some("P")).unwrap(), distribution(counts), "{outcomes}");
            drop(connection);
            std::fs::remove_dir_all(directory).unwrap();
        }

        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 10, 19, 10, 0);
        let cards = insert_package(&connection, "P", 1, now);
        start_review(&mut connection, &cards[0], now).unwrap();
        assert_eq!(
            get_package_card_review_distribution(&connection, Some("P")).unwrap(),
            distribution([0, 1, 0, 0, 0, 0, 0]),
            "A displayed card is seen, but an unanswered review is not a validation."
        );
        complete_reviews(&mut connection, &cards[0], now, "GGG");
        start_review(&mut connection, &cards[0], now + Duration::hours(1)).unwrap();
        assert_eq!(get_package_card_review_distribution(&connection, Some("P")).unwrap(), distribution([0, 0, 0, 0, 1, 0, 0]));
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn review_timeline_statistics_filters_package_and_local_date_range() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let created = utc(2026, 10, 4, 9, 0);
        let first = insert_package(&connection, "P1", 2, created);
        let second = insert_package(&connection, "P2", 1, created);
        review(&mut connection, &first[0], utc(2026, 10, 5, 4, 0), utc(2026, 10, 5, 4, 1), ReviewOutcome::Good);
        review(&mut connection, &first[1], utc(2026, 10, 6, 4, 0), utc(2026, 10, 6, 4, 1), ReviewOutcome::Passed);
        review(&mut connection, &second[0], utc(2026, 10, 5, 5, 0), utc(2026, 10, 5, 5, 1), ReviewOutcome::Easy);
        let eastern = FixedOffset::west_opt(4 * 3600).unwrap();
        let day = date(2026, 10, 5);
        let package = get_review_timeline_statistics(&connection, Some("P1"), day, day, &eastern).unwrap();
        assert_eq!(package.periods.len(), 1);
        assert_eq!((package.periods[0].presented, package.periods[0].good, package.periods[0].passed), (1, 1, 0));
        let global = get_review_timeline_statistics(&connection, None, day, day, &eastern).unwrap();
        let period = &global.periods[0];
        assert_eq!((period.presented, period.good, period.easy, period.passed), (2, 1, 1, 0));
        assert!(delete_package(&mut connection, "P1").unwrap());
        let deleted = get_review_timeline_statistics(&connection, Some("P1"), day, day, &eastern).unwrap();
        assert_eq!(deleted.periods[0].presented, 0);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn card_level_timeline_filters_packages_and_matches_current_distribution() {
        let (database, directory) = database();
        let mut connection = database.open().unwrap();
        let now = utc(2026, 11, 3, 10, 0);
        let first = insert_package(&connection, "P1", 2, now - Duration::days(2));
        insert_package(&connection, "P2", 1, now - Duration::days(1));
        complete_reviews(&mut connection, &first[0], now - Duration::days(1), "G");
        connection.execute("UPDATE card_review_state SET level = 5 WHERE card_id = ?1", [&first[1]]).unwrap();
        let (from, to) = (date(2026, 11, 1), date(2026, 11, 3));
        let periods = get_card_level_timeline(&connection, Some("P1"), from, to, &Utc, now).unwrap();
        assert_eq!(periods[0].distribution, distribution([2, 0, 0, 0, 0, 0, 0]));
        assert_eq!(periods[1].distribution, distribution([1, 0, 1, 0, 0, 0, 0]));
        assert_eq!(periods[2].distribution, get_package_card_review_distribution(&connection, Some("P1")).unwrap());
        let global = get_card_level_timeline(&connection, None, from, to, &Utc, now).unwrap();
        assert_eq!(global[2].distribution.total(), 3);
        assert_eq!(global[2].distribution, get_package_card_review_distribution(&connection, None).unwrap());
        assert!(delete_package(&mut connection, "P1").unwrap());
        let after_deletion = get_card_level_timeline(&connection, None, from, to, &Utc, now).unwrap();
        assert_eq!(after_deletion[0].distribution.total(), 0);
        assert_eq!(after_deletion[2].distribution.total(), 1);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn statistics_serialize_with_camel_case_and_iso_dates() {
        let period = CardLevelTimelinePeriod {
            start_date: date(2026, 11, 1),
            end_date: date(2026, 11, 7),
            distribution: distribution([1, 0, 0, 0, 0, 0, 2]),
        };
        let json = serde_json::to_value(&period).unwrap();
        assert_eq!(json["startDate"], "2026-11-01");
        assert_eq!(json["distribution"]["level5OrAbove"], 2);
        assert_eq!(serde_json::to_value(ReviewTimelineGranularity::Weekly).unwrap(), "weekly");
    }
}
