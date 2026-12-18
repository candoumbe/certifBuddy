use std::cmp::Ordering;
use std::collections::{HashMap, HashSet};

const TICKS_PER_MINUTE: i64 = 600_000_000;
const MAX_DATETIME_TICKS: i64 = 3_155_378_975_999_999_999;

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum ReviewOutcome {
    Again,
    Hard,
    Good,
    Easy,
    Passed,
    NoResult,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct CardReviewState {
    pub card_id: String,
    pub level: i32,
    // UTC ticks since 0001-01-01, matching DateTimeOffset's 100 ns precision.
    pub due_at_utc_ticks: i64,
    pub last_reviewed_at_utc_ticks: Option<i64>,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub enum SchedulerError {
    InvalidLevel,
    LevelOverflow,
    InvalidTimestamp,
    InvalidOutcome,
    InvalidFrequencyDistribution,
    InvalidSample,
    MissingPackage(String),
}

pub fn calculate_next_level(level: i32, outcome: ReviewOutcome) -> Result<i32, SchedulerError> {
    if level < 0 {
        return Err(SchedulerError::InvalidLevel);
    }

    match outcome {
        ReviewOutcome::Again => Ok(0),
        ReviewOutcome::Hard | ReviewOutcome::Passed | ReviewOutcome::NoResult => Ok(level),
        ReviewOutcome::Good => level.checked_add(1).ok_or(SchedulerError::LevelOverflow),
        ReviewOutcome::Easy => level.checked_add(2).ok_or(SchedulerError::LevelOverflow),
    }
}

pub fn next_review_delay_minutes(
    level: i32,
    outcome: ReviewOutcome,
) -> Result<i64, SchedulerError> {
    let next_level = calculate_next_level(level, outcome)?;
    match outcome {
        ReviewOutcome::Again => Ok(2),
        ReviewOutcome::Hard => Ok(8),
        ReviewOutcome::Passed | ReviewOutcome::NoResult => Err(SchedulerError::InvalidOutcome),
        ReviewOutcome::Good | ReviewOutcome::Easy => match next_level {
            1 => Ok(60),
            2 => Ok(240),
            3 => Ok(1_440),
            4 => Ok(4_320),
            5.. => Ok(10_080),
            _ => Err(SchedulerError::InvalidLevel),
        },
    }
}

pub fn calculate_next_state(
    state: &CardReviewState,
    outcome: ReviewOutcome,
    finalized_at_utc_ticks: i64,
) -> Result<CardReviewState, SchedulerError> {
    let level = calculate_next_level(state.level, outcome)?;
    if matches!(outcome, ReviewOutcome::Passed | ReviewOutcome::NoResult) {
        return Ok(state.clone());
    }

    if !(0..=MAX_DATETIME_TICKS).contains(&finalized_at_utc_ticks) {
        return Err(SchedulerError::InvalidTimestamp);
    }
    let delay = next_review_delay_minutes(state.level, outcome)? * TICKS_PER_MINUTE;
    let due_at_utc_ticks = finalized_at_utc_ticks
        .checked_add(delay)
        .filter(|value| *value <= MAX_DATETIME_TICKS)
        .ok_or(SchedulerError::InvalidTimestamp)?;

    Ok(CardReviewState {
        card_id: state.card_id.clone(),
        level,
        due_at_utc_ticks,
        last_reviewed_at_utc_ticks: Some(finalized_at_utc_ticks),
    })
}

fn ordinal_compare(left: &str, right: &str) -> Ordering {
    left.encode_utf16().cmp(right.encode_utf16())
}

pub fn select_next_card<'a>(
    states: &'a [CardReviewState],
    last_card_id: Option<&str>,
    excluded_card_ids: &HashSet<String>,
    package_ids_by_card_id: Option<&HashMap<String, String>>,
) -> Result<Option<&'a CardReviewState>, SchedulerError> {
    let eligible = states
        .iter()
        .filter(|state| !excluded_card_ids.contains(&state.card_id))
        .collect();
    select_from_eligible(eligible, last_card_id, package_ids_by_card_id)
}

fn select_from_eligible<'a>(
    mut eligible: Vec<&'a CardReviewState>,
    last_card_id: Option<&str>,
    package_ids_by_card_id: Option<&HashMap<String, String>>,
) -> Result<Option<&'a CardReviewState>, SchedulerError> {
    eligible.sort_by(|left, right| {
        left.level
            .cmp(&right.level)
            .then(left.due_at_utc_ticks.cmp(&right.due_at_utc_ticks))
            .then_with(|| ordinal_compare(&left.card_id, &right.card_id))
    });

    let Some(lowest_level) = eligible.first().map(|state| state.level) else {
        return Ok(None);
    };
    eligible.retain(|state| state.level == lowest_level);

    if let Some(packages) = package_ids_by_card_id {
        let last_package = last_card_id.and_then(|id| packages.get(id));
        let mut package_ids = Vec::new();
        for state in &eligible {
            let package = packages
                .get(&state.card_id)
                .ok_or_else(|| SchedulerError::MissingPackage(state.card_id.clone()))?;
            if !package_ids.contains(&package) {
                package_ids.push(package);
            }
        }
        package_ids.sort_by(|left, right| ordinal_compare(left, right));
        let selected_package = package_ids
            .iter()
            .copied()
            .find(|id| last_package.is_none_or(|last| ordinal_compare(id, last).is_gt()))
            .unwrap_or(package_ids[0]);
        eligible.retain(|state| packages.get(&state.card_id) == Some(selected_package));
    }

    Ok(eligible
        .iter()
        .copied()
        .find(|state| Some(state.card_id.as_str()) != last_card_id)
        .or_else(|| eligible.first().copied()))
}

pub fn select_next_card_by_package_frequency<'a>(
    states: &'a [CardReviewState],
    package_ids_by_card_id: &HashMap<String, String>,
    percentages: &HashMap<String, i32>,
    sample: f64,
    last_card_id: Option<&str>,
    excluded_card_ids: &HashSet<String>,
) -> Result<Option<&'a CardReviewState>, SchedulerError> {
    if percentages.is_empty()
        || percentages.len() > 100
        || percentages
            .iter()
            .any(|(id, percentage)| id.trim().is_empty() || !(1..=100).contains(percentage))
        || percentages.values().sum::<i32>() != 100
    {
        return Err(SchedulerError::InvalidFrequencyDistribution);
    }
    if !sample.is_finite() || !(0.0..1.0).contains(&sample) {
        return Err(SchedulerError::InvalidSample);
    }

    let mut packages: HashMap<&str, Vec<&CardReviewState>> = HashMap::new();
    for state in states
        .iter()
        .filter(|state| !excluded_card_ids.contains(&state.card_id))
    {
        let package_id = package_ids_by_card_id
            .get(&state.card_id)
            .ok_or_else(|| SchedulerError::MissingPackage(state.card_id.clone()))?;
        if !percentages.contains_key(package_id) {
            return Err(SchedulerError::MissingPackage(package_id.clone()));
        }
        packages.entry(package_id).or_default().push(state);
    }
    if packages.is_empty() {
        return Ok(None);
    }

    let mut package_ids: Vec<_> = packages.keys().copied().collect();
    package_ids.sort_by(|left, right| ordinal_compare(left, right));
    let threshold = sample * package_ids.iter().map(|id| percentages[*id]).sum::<i32>() as f64;
    let mut cumulative = 0;
    for package_id in package_ids {
        cumulative += percentages[package_id];
        if threshold < f64::from(cumulative) {
            return select_from_eligible(packages[package_id].clone(), last_card_id, None);
        }
    }
    Err(SchedulerError::InvalidSample)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn state(id: &str, level: i32, due: i64) -> CardReviewState {
        CardReviewState {
            card_id: id.to_owned(),
            level,
            due_at_utc_ticks: due,
            last_reviewed_at_utc_ticks: Some(5),
        }
    }

    #[test]
    fn assessments_update_level_and_deadline_like_v1() {
        let cases = [
            (4, ReviewOutcome::Again, 0, 2),
            (3, ReviewOutcome::Hard, 3, 8),
            (0, ReviewOutcome::Good, 1, 60),
            (1, ReviewOutcome::Good, 2, 240),
            (2, ReviewOutcome::Good, 3, 1_440),
            (3, ReviewOutcome::Good, 4, 4_320),
            (4, ReviewOutcome::Good, 5, 10_080),
            (6, ReviewOutcome::Easy, 8, 10_080),
        ];
        for (level, outcome, expected_level, minutes) in cases {
            let next = calculate_next_state(&state("card", level, 42), outcome, 100).unwrap();
            assert_eq!(next.level, expected_level);
            assert_eq!(next.due_at_utc_ticks, 100 + minutes * TICKS_PER_MINUTE);
            assert_eq!(next.last_reviewed_at_utc_ticks, Some(100));
        }
    }

    #[test]
    fn pass_and_no_result_preserve_state() {
        let original = state("card", 3, 42);
        for outcome in [ReviewOutcome::Passed, ReviewOutcome::NoResult] {
            assert_eq!(
                calculate_next_state(&original, outcome, 100),
                Ok(original.clone())
            );
            assert_eq!(
                next_review_delay_minutes(3, outcome),
                Err(SchedulerError::InvalidOutcome)
            );
        }
    }

    #[test]
    fn invalid_level_and_overflows_are_rejected() {
        assert_eq!(
            calculate_next_level(-1, ReviewOutcome::Good),
            Err(SchedulerError::InvalidLevel)
        );
        assert_eq!(
            calculate_next_level(i32::MAX, ReviewOutcome::Good),
            Err(SchedulerError::LevelOverflow)
        );
        assert_eq!(
            calculate_next_level(i32::MAX - 1, ReviewOutcome::Easy),
            Err(SchedulerError::LevelOverflow)
        );
        assert_eq!(
            calculate_next_state(
                &state("card", 0, 42),
                ReviewOutcome::Again,
                MAX_DATETIME_TICKS
            ),
            Err(SchedulerError::InvalidTimestamp)
        );
    }

    #[test]
    fn selection_prioritizes_level_then_due_and_excludes_presented_cards() {
        let states = [
            state("high", 1, 0),
            state("low-b", 0, 20),
            state("low-a", 0, 20),
        ];
        let mut excluded = HashSet::new();
        assert_eq!(
            select_next_card(&states, None, &excluded, None)
                .unwrap()
                .unwrap()
                .card_id,
            "low-a"
        );
        excluded.insert("low-a".to_owned());
        assert_eq!(
            select_next_card(&states, None, &excluded, None)
                .unwrap()
                .unwrap()
                .card_id,
            "low-b"
        );
        assert_eq!(
            select_next_card(&states, Some("low-b"), &excluded, None)
                .unwrap()
                .unwrap()
                .card_id,
            "low-b"
        );
        excluded.extend(["low-b".to_owned(), "high".to_owned()]);
        assert_eq!(
            select_next_card(&states, None, &excluded, None).unwrap(),
            None
        );
    }

    #[test]
    fn selection_rotates_packages_even_when_last_card_is_excluded() {
        let states = [state("a0", 0, 1), state("a1", 0, 1), state("b0", 0, 1)];
        let packages = HashMap::from([
            ("a0".to_owned(), "a".to_owned()),
            ("a1".to_owned(), "a".to_owned()),
            ("b0".to_owned(), "b".to_owned()),
        ]);
        let excluded = HashSet::from(["a0".to_owned()]);
        assert_eq!(
            select_next_card(&states, Some("a0"), &excluded, Some(&packages))
                .unwrap()
                .unwrap()
                .card_id,
            "b0"
        );
    }

    #[test]
    fn weighted_selection_uses_eligible_package_weights_and_boundaries() {
        let states = [state("a0", 0, 1), state("b0", 0, 1), state("c0", 0, 1)];
        let packages = HashMap::from([
            ("a0".into(), "a".into()),
            ("b0".into(), "b".into()),
            ("c0".into(), "c".into()),
        ]);
        let percentages = HashMap::from([("a".into(), 20), ("b".into(), 30), ("c".into(), 50)]);
        let excluded = HashSet::from(["c0".to_owned()]);
        assert_eq!(
            select_next_card_by_package_frequency(
                &states,
                &packages,
                &percentages,
                0.39,
                None,
                &excluded
            )
            .unwrap()
            .unwrap()
            .card_id,
            "a0"
        );
        assert_eq!(
            select_next_card_by_package_frequency(
                &states,
                &packages,
                &percentages,
                0.4,
                None,
                &excluded
            )
            .unwrap()
            .unwrap()
            .card_id,
            "b0"
        );
        assert_eq!(
            select_next_card_by_package_frequency(
                &states,
                &packages,
                &percentages,
                1.0,
                None,
                &excluded
            ),
            Err(SchedulerError::InvalidSample)
        );
    }

    #[test]
    fn selection_reports_missing_package_and_invalid_frequencies() {
        let states = [state("card", 0, 1)];
        let excluded = HashSet::new();
        let packages = HashMap::new();
        assert_eq!(
            select_next_card(&states, None, &excluded, Some(&packages)),
            Err(SchedulerError::MissingPackage("card".into()))
        );
        assert_eq!(
            select_next_card_by_package_frequency(
                &states,
                &packages,
                &HashMap::from([("a".into(), 99)]),
                0.0,
                None,
                &excluded
            ),
            Err(SchedulerError::InvalidFrequencyDistribution)
        );
    }
}
