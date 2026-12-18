import { invoke } from "@tauri-apps/api/core";

/** Mirrors `PackageCardReviewDistribution`: unseen cards, then levels 0 to 5+. */
export type CardDistribution = {
  unseen: number;
  level0: number;
  level1: number;
  level2: number;
  level3: number;
  level4: number;
  level5OrAbove: number;
};

export type ReviewStatistics = {
  presented: number;
  again: number;
  hard: number;
  good: number;
  easy: number;
  passed: number;
  noResult: number;
  cardsDue: number;
  nextDueAt: string | null;
  averageReviewLevel: number | null;
};

export type ActivityDay = { date: string; reviews: number; level: 0 | 1 | 2 | 3 | 4 };

export type StatisticsSummary = {
  statistics: ReviewStatistics;
  cardDistribution: CardDistribution;
  activity: ActivityDay[];
};

export type Granularity = "daily" | "weekly" | "monthly";

export type TimelinePeriod = {
  startDate: string;
  endDate: string;
  presented: number;
  again: number;
  hard: number;
  good: number;
  easy: number;
  passed: number;
  noResult: number;
  inProgress: number;
};

export type LevelPeriod = { startDate: string; endDate: string; distribution: CardDistribution };

export type OutcomeDistribution = { again: number; hard: number; good: number; easy: number };

export type StatisticsTimeline = {
  granularity: Granularity;
  periods: TimelinePeriod[];
  levelPeriods: LevelPeriod[];
  outcomeDistribution: OutcomeDistribution;
};

export const statisticsApi = {
  summary: (packageId: string | null) => invoke<StatisticsSummary>("get_statistics_summary", { packageId }),
  timeline: (packageId: string | null, startDate: string, endDate: string) =>
    invoke<StatisticsTimeline>("get_statistics_timeline", { packageId, startDate, endDate }),
};
