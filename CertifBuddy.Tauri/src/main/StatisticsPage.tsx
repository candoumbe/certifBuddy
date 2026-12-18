import { useEffect, useRef, useState } from "react";
import { listen } from "@tauri-apps/api/event";
import { showStorageError, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { ActivityHeatmap } from "./statistics/ActivityHeatmap";
import { CardDistributionChart } from "./statistics/CardDistributionChart";
import { useHoverTooltip } from "./statistics/HoverTooltip";
import { TimelineLineChart } from "./statistics/TimelineLineChart";
import {
  categoryColors,
  categoryLabel,
  createLevelTimelineChart,
  createPieSlices,
  createTimelineChart,
  distributionTotal,
  formatCount,
  formatDecimal,
  localDay,
} from "./statistics/chartData";
import { statisticsApi, type OutcomeDistribution, type StatisticsSummary, type StatisticsTimeline } from "./statistics/types";
import "./statistics.css";

type Filters = { packageId: string | null; startDate: string; endDate: string };

// The v1 page keeps its filters for the whole session; they start on the last thirty days.
let sessionFilters: Filters | null = null;

type SummaryState = { kind: "none" } | { kind: "loaded"; data: StatisticsSummary } | { kind: "error" };
type TimelineState = { kind: "none" } | { kind: "loaded"; data: StatisticsTimeline } | { kind: "error" } | { kind: "range" };

const outcomeRows: { key: string; field: keyof OutcomeDistribution; color: string }[] = [
  { key: "ReviewAgainCount", field: "again", color: "var(--ErrorBrush)" },
  { key: "ReviewHardCount", field: "hard", color: "var(--MagellanWarningBrush)" },
  { key: "ReviewGoodCount", field: "good", color: "var(--MagellanSuccessBrush)" },
  { key: "ReviewEasyCount", field: "easy", color: "var(--MagellanInfoBrush)" },
];

export function StatisticsPage({ snapshot }: { snapshot: Snapshot }) {
  const { t, f, language } = useI18n();
  const [filters, setFilters] = useState<Filters>(
    () => (sessionFilters ??= { packageId: null, startDate: localDay(-29), endDate: localDay() }),
  );
  const [summary, setSummary] = useState<SummaryState>({ kind: "none" });
  const [timeline, setTimeline] = useState<TimelineState>({ kind: "none" });
  const filtersRef = useRef(filters);
  const languageRef = useRef(language);
  languageRef.current = language;
  const summaryRequest = useRef(0);
  const timelineRequest = useRef(0);
  const outcomeTooltip = useHoverTooltip();

  async function loadSummary(current: Filters) {
    const request = ++summaryRequest.current;
    try {
      const data = await statisticsApi.summary(current.packageId);
      if (request === summaryRequest.current) setSummary({ kind: "loaded", data });
    } catch (error) {
      if (request !== summaryRequest.current) return;
      setSummary({ kind: "error" });
      await showStorageError("StatisticsNotLoaded", error, languageRef.current);
    }
  }

  async function loadTimeline(current: Filters) {
    const request = ++timelineRequest.current;
    if (!current.startDate || !current.endDate || current.startDate > current.endDate) {
      setTimeline({ kind: "range" });
      return;
    }
    try {
      const data = await statisticsApi.timeline(current.packageId, current.startDate, current.endDate);
      if (request === timelineRequest.current) setTimeline({ kind: "loaded", data });
    } catch (error) {
      if (request !== timelineRequest.current) return;
      setTimeline({ kind: "error" });
      await showStorageError("StatisticsNotLoaded", error, languageRef.current);
    }
  }

  function applyFilters(next: Filters, refreshSummary: boolean) {
    sessionFilters = next;
    filtersRef.current = next;
    setFilters(next);
    if (refreshSummary) void loadSummary(next);
    void loadTimeline(next);
  }

  // `RefreshStatisticsPackageOptions` + `RefreshStatistics`: a removed package falls back to all packages.
  const packagesKey = snapshot.packages
    .map((summary) => `${summary.package.id}\u0000${summary.package.name}\u0000${summary.cardCount}`)
    .join("\u0001");
  useEffect(() => {
    const current = filtersRef.current;
    const exists = current.packageId === null || snapshot.packages.some((item) => item.package.id === current.packageId);
    applyFilters(exists ? current : { ...current, packageId: null }, true);
  }, [packagesKey]);

  useEffect(() => {
    const unlisten = listen("statistics-changed", () => applyFilters(filtersRef.current, true));
    return () => void unlisten.then((stop) => stop());
  }, []);

  const scopeOptions = [
    { id: "", name: t("StatisticsGlobalScope") },
    ...snapshot.packages.map((item) => ({ id: item.package.id, name: item.package.name })),
  ];

  const summaryData = summary.kind === "loaded" ? summary.data : null;
  const pie = summaryData ? createPieSlices(summaryData.cardDistribution, language) : null;
  const timelineData = timeline.kind === "loaded" ? timeline.data : null;
  const hasEvents = timelineData?.periods.some((period) => period.presented > 0) ?? false;
  const presentationChart = timelineData && hasEvents ? createTimelineChart(timelineData.granularity, timelineData.periods, language) : null;
  const hasCards = timelineData?.levelPeriods.some((period) => distributionTotal(period.distribution) > 0) ?? false;
  const levelChart = timelineData && hasCards ? createLevelTimelineChart(timelineData.granularity, timelineData.levelPeriods, language) : null;
  const outcomes = timelineData?.outcomeDistribution;
  const hasAssessments = outcomes ? outcomes.again + outcomes.hard + outcomes.good + outcomes.easy > 0 : false;
  // Bars are scaled relative to the most frequent outcome so the largest one fills the gauge.
  const outcomeMaximum = outcomes ? Math.max(outcomes.again, outcomes.hard, outcomes.good, outcomes.easy) : 0;

  const averageLevel = summaryData?.statistics.averageReviewLevel;
  const summaryRows = summaryData
    ? [
        { label: t("PromptsShown"), value: formatCount(summaryData.statistics.presented, language) },
        {
          label: t("AverageReviewLevel"),
          value: averageLevel === null || averageLevel === undefined ? "—" : formatDecimal(averageLevel, language, { min: 1, max: 1 }),
        },
      ]
    : [];

  return (
    <div className="page">
      <div className="page-body statistics-page">
        <h1 className="page-title">{t("StatisticsHeading")}</h1>
        <p className="page-subtitle page-subtitle-gap">{t("StatisticsSubtitle")}</p>

        {/* Filter bar: scope applies to every view, the period to the outcome and timeline charts. */}
        <section className="card" style={{ marginTop: 24 }}>
          <h2 className="section-heading">{t("StatisticsFiltersHeading")}</h2>
          <div className="statistics-filters">
            <label className="field" style={{ width: 260 }}>
              <span className="field-label">{t("StatisticsScopeLabel")}</span>
              <select
                className="select"
                value={filters.packageId ?? ""}
                onChange={(event) => applyFilters({ ...filters, packageId: event.target.value || null }, true)}
              >
                {scopeOptions.map((option) => (
                  <option key={option.id} value={option.id}>
                    {option.name}
                  </option>
                ))}
              </select>
            </label>
            <label className="field" style={{ width: 180 }}>
              <span className="field-label">{t("StatisticsStartDate")}</span>
              <input
                type="date"
                className="input"
                value={filters.startDate}
                onChange={(event) => applyFilters({ ...filters, startDate: event.target.value }, false)}
              />
            </label>
            <label className="field" style={{ width: 180 }}>
              <span className="field-label">{t("StatisticsEndDate")}</span>
              <input
                type="date"
                className="input"
                value={filters.endDate}
                onChange={(event) => applyFilters({ ...filters, endDate: event.target.value }, false)}
              />
            </label>
            <button className="btn btn-primary statistics-apply" onClick={() => applyFilters(filters, false)}>
              {t("StatisticsApplyFilters")}
            </button>
          </div>
          {timeline.kind === "range" && (
            <p className="validation-text" style={{ marginTop: 4 }} role="alert">
              {t("StatisticsDateRangeInvalid")}
            </p>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsActivityHeading")}</h2>
          {summary.kind === "error" && (
            <p className="validation-text" style={{ marginTop: 10 }}>
              {t("StatisticsActivityError")}
            </p>
          )}
          <div style={{ marginTop: 14 }}>{summaryData && <ActivityHeatmap days={summaryData.activity} />}</div>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsCurrentSummaryHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("StatisticsCurrentSummaryDescription")}
          </p>
          <div style={{ marginTop: 12 }}>
            {summaryRows.map((row) => (
              <div key={row.label} className="statistics-summary-row">
                <span className="secondary-text">{row.label}</span>
                <span className="body-text statistics-summary-value">{row.value}</span>
              </div>
            ))}
          </div>
          {summaryData && summaryData.statistics.presented === 0 && (
            <p className="secondary-text" style={{ marginTop: 8 }}>
              {t("StatisticsSummaryNoEvents")}
            </p>
          )}
          {summary.kind === "error" && (
            <p className="validation-text" style={{ marginTop: 8 }}>
              {t("StatisticsNotLoaded")}
            </p>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsCardDistributionHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("StatisticsCardDistributionDescription")}
          </p>
          {pie && pie.total === 0 && (
            <p className="secondary-text" style={{ marginTop: 10 }}>
              {t("StatisticsCardDistributionNoCards")}
            </p>
          )}
          {pie && pie.total > 0 && (
            <div style={{ marginTop: 16 }}>
              <CardDistributionChart slices={pie.slices} />
            </div>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsOutcomeHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("StatisticsOutcomeDescription")}
          </p>
          {outcomes && !hasAssessments && (
            <p className="secondary-text" style={{ marginTop: 10 }}>
              {t("StatisticsNoOutcomes")}
            </p>
          )}
          {outcomes && hasAssessments && (
            <div style={{ marginTop: 14 }}>
              {outcomeRows.map((row) => {
                const label = t(row.key);
                const count = outcomes[row.field];
                const accessible = f("StatisticsOutcomeAccessibleValue", label, count);
                const ratio = outcomeMaximum > 0 ? count / outcomeMaximum : 0;
                return (
                  <div key={row.key} className="statistics-outcome-row" aria-label={accessible} {...outcomeTooltip.bind(accessible)}>
                    <div className="statistics-outcome-header">
                      <span className="body-text">{label}</span>
                      <span className="body-text statistics-outcome-count">{count}</span>
                    </div>
                    <div className="progress" style={{ marginTop: 6 }}>
                      <div style={{ width: `${ratio * 100}%`, background: row.color }} />
                    </div>
                  </div>
                );
              })}
              {outcomeTooltip.tooltip}
            </div>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsTimelineHeading")}</h2>
          {timelineData && !hasEvents && (
            <p className="secondary-text" style={{ marginTop: 10 }}>
              {t("StatisticsNoTimelineData")}
            </p>
          )}
          {timeline.kind === "error" && (
            <p className="validation-text" style={{ marginTop: 10 }}>
              {t("StatisticsNotLoaded")}
            </p>
          )}
          {presentationChart && (
            <div style={{ marginTop: 10 }}>
              <p className="caption" style={{ fontWeight: 600 }}>
                {presentationChart.granularityLabel}
              </p>
              <div style={{ marginTop: 10 }}>
                <TimelineLineChart periods={presentationChart.periods} ariaLabel={t("StatisticsTimelineHeading")} />
              </div>
            </div>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("StatisticsLevelTimelineHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("StatisticsLevelTimelineDescription")}
          </p>
          {timelineData && !hasCards && (
            <p className="secondary-text" style={{ marginTop: 10 }}>
              {t("StatisticsCardDistributionNoCards")}
            </p>
          )}
          {timelineData && levelChart && (
            <div>
              <div style={{ marginTop: 10 }}>
                <TimelineLineChart
                  periods={levelChart}
                  levelPeriods={timelineData.levelPeriods}
                  ariaLabel={t("StatisticsLevelTimelineHeading")}
                />
              </div>
              <div className="statistics-level-legend">
                {categoryColors.map((color, category) => (
                  <div key={category} className="statistics-level-legend-item">
                    <span className="statistics-swatch" style={{ background: color, marginRight: 6 }} />
                    <span className="caption">{categoryLabel(category, language)}</span>
                  </div>
                ))}
              </div>
            </div>
          )}
        </section>
      </div>
    </div>
  );
}
