//! Statistics page commands (`MainWindow.Statistics`).

use chrono::{Local, NaiveDate, Utc};
use serde::Serialize;
use tauri::AppHandle;

use super::commands::{CommandResult, database};
use crate::storage::database::StorageError;
use crate::storage::statistics::{
    CardLevelTimelinePeriod, PackageCardReviewDistribution, ReviewOutcomeDistribution,
    ReviewStatistics, ReviewTimelineGranularity, ReviewTimelinePeriod, StatisticsActivityDay,
    activity_heatmap, aggregate_outcome_distribution, get_card_level_timeline,
    get_package_card_review_distribution, get_review_statistics, get_review_timeline_statistics,
    get_statistics_events,
};

/// Scope-dependent views: current indicators, card status and the 52-week activity.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct StatisticsSummary {
    pub statistics: ReviewStatistics,
    pub card_distribution: PackageCardReviewDistribution,
    pub activity: Vec<StatisticsActivityDay>,
}

/// Period-dependent views: presentations, card levels and self-assessments.
#[derive(Debug, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct StatisticsTimeline {
    pub granularity: ReviewTimelineGranularity,
    pub periods: Vec<ReviewTimelinePeriod>,
    pub level_periods: Vec<CardLevelTimelinePeriod>,
    pub outcome_distribution: ReviewOutcomeDistribution,
}

fn parse_day(value: &str) -> Result<NaiveDate, StorageError> {
    NaiveDate::parse_from_str(value, "%Y-%m-%d")
        .map_err(|_| StorageError::invalid(format!("Date invalide : {value}.")))
}

/// `RefreshStatisticsSummary`: computed in the local time zone, at the current instant.
#[tauri::command(async)]
pub fn get_statistics_summary(app: AppHandle, package_id: Option<String>) -> CommandResult<StatisticsSummary> {
    let connection = database(&app).open()?;
    let package_id = package_id.as_deref();
    let now = Utc::now();
    let statistics = get_review_statistics(&connection, package_id, now)?;
    let card_distribution = get_package_card_review_distribution(&connection, package_id)?;
    let events = get_statistics_events(&connection, package_id)?;
    let activity = activity_heatmap(&events, Local::now().date_naive(), &Local)?;
    Ok(StatisticsSummary { statistics, card_distribution, activity })
}

/// `RefreshStatisticsTimeline`: `start_date` and `end_date` are inclusive `YYYY-MM-DD` local dates.
#[tauri::command(async)]
pub fn get_statistics_timeline(
    app: AppHandle,
    package_id: Option<String>,
    start_date: String,
    end_date: String,
) -> CommandResult<StatisticsTimeline> {
    let (start, end) = (parse_day(&start_date)?, parse_day(&end_date)?);
    if start > end {
        return Err(StorageError::invalid(
            "La date de début doit être antérieure ou égale à la date de fin.",
        )
        .into());
    }
    let connection = database(&app).open()?;
    let package_id = package_id.as_deref();
    let timeline = get_review_timeline_statistics(&connection, package_id, start, end, &Local)?;
    let level_periods = get_card_level_timeline(&connection, package_id, start, end, &Local, Utc::now())?;
    let outcome_distribution = aggregate_outcome_distribution(&timeline.periods);
    Ok(StatisticsTimeline {
        granularity: timeline.granularity,
        periods: timeline.periods,
        level_periods,
        outcome_distribution,
    })
}
