import { format, text, type Language } from "../../i18n";
import type { CardDistribution, Granularity, LevelPeriod, TimelinePeriod } from "./types";

const cultures: Record<Language, string> = { fr: "fr-FR", en: "en-US" };

// .NET "MMM" abbreviations for fr-FR and en-US, used by the "d MMM" period labels.
const monthAbbreviations: Record<Language, string[]> = {
  fr: ["janv.", "févr.", "mars", "avr.", "mai", "juin", "juil.", "août", "sept.", "oct.", "nov.", "déc."],
  en: ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
};

/** `ToString("N0", culture)`. */
export function formatCount(value: number, language: Language): string {
  return new Intl.NumberFormat(cultures[language], { maximumFractionDigits: 0 }).format(value);
}

/** `ToString("0.#")` and `ToString("0.0")` without grouping. */
export function formatDecimal(value: number, language: Language, fractionDigits: { min: number; max: number }): string {
  return new Intl.NumberFormat(cultures[language], {
    useGrouping: false,
    minimumFractionDigits: fractionDigits.min,
    maximumFractionDigits: fractionDigits.max,
  }).format(value);
}

/** .NET `Math.Round` default (`MidpointRounding.ToEven`). */
export function roundHalfEven(value: number): number {
  const floor = Math.floor(value);
  const difference = value - floor;
  if (difference > 0.5) return floor + 1;
  if (difference < 0.5) return floor;
  return floor % 2 === 0 ? floor : floor + 1;
}

function parseDay(value: string): { year: number; month: number; day: number } {
  const [year, month, day] = value.split("-").map(Number);
  return { year, month, day };
}

/** `ToString("d", culture)`: `dd/MM/yyyy` in French, `M/d/yyyy` in English. */
export function formatShortDate(value: string, language: Language): string {
  const { year, month, day } = parseDay(value);
  return language === "fr"
    ? `${String(day).padStart(2, "0")}/${String(month).padStart(2, "0")}/${year}`
    : `${month}/${day}/${year}`;
}

function formatDayMonth(value: string, language: Language): string {
  const { month, day } = parseDay(value);
  return `${day} ${monthAbbreviations[language][month - 1]}`;
}

/** `ReviewTimelineFilter.ForLastThirtyDays`, with the local date in `YYYY-MM-DD` form. */
export function localDay(offsetDays = 0): string {
  const date = new Date();
  date.setDate(date.getDate() + offsetDays);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}

export function distributionCounts(distribution: CardDistribution): number[] {
  return [
    distribution.unseen,
    distribution.level0,
    distribution.level1,
    distribution.level2,
    distribution.level3,
    distribution.level4,
    distribution.level5OrAbove,
  ];
}

export function distributionTotal(distribution: CardDistribution): number {
  return distributionCounts(distribution).reduce((sum, count) => sum + count, 0);
}

export function cumulativeCounts(distribution: CardDistribution): number[] {
  const counts = distributionCounts(distribution);
  for (let index = 1; index < counts.length; index++) counts[index] += counts[index - 1];
  return counts;
}

/** `StatisticsPieChartData.CategoryBrushes`: unseen, then levels 0 to 5+. */
export const categoryColors = [
  "var(--MagellanChartUnseenBrush)",
  "var(--ErrorBrush)",
  "var(--MagellanWarningBrush)",
  "var(--AccentHoverBrush)",
  "var(--MagellanInfoBrush)",
  "var(--AccentBrush)",
  "var(--MagellanSuccessBrush)",
];

/** "Non vues", then "Niveau 0" … "Niveau 5+". */
export function categoryLabel(category: number, language: Language): string {
  return category === 0
    ? text("StatisticsUnseenCards", language)
    : format("StatisticsCardLevel", language, category === 6 ? "5+" : String(category - 1));
}

export type PieSlice = { label: string; count: number; color: string; path: string | null; description: string };

function pointOnCircle(angle: number, center: number, radius: number): [number, number] {
  const radians = (angle * Math.PI) / 180;
  return [center + radius * Math.cos(radians), center + radius * Math.sin(radians)];
}

/** `StatisticsPieChartData.CreateWedge` in a 100×100 box; `null` draws the full circle. */
function wedgePath(startAngle: number, sweepAngle: number): string | null {
  const center = 50;
  const radius = 48;
  if (sweepAngle >= 360 - 0.001) return null;
  const [startX, startY] = pointOnCircle(startAngle, center, radius);
  const [endX, endY] = pointOnCircle(startAngle + sweepAngle, center, radius);
  return `M ${center} ${center} L ${startX} ${startY} A ${radius} ${radius} 0 ${sweepAngle > 180 ? 1 : 0} 1 ${endX} ${endY} Z`;
}

/** Decimal percentage rounded away from zero to one decimal, like `ToString("0.#")` on a decimal. */
function formatPercentage(count: number, total: number, language: Language): string {
  const tenths = Math.floor((count * 2000 + total) / (2 * total));
  const whole = Math.floor(tenths / 10);
  const fraction = tenths % 10;
  const number = fraction === 0 ? String(whole) : `${whole}${language === "fr" ? "," : "."}${fraction}`;
  return number + (language === "fr" ? " %" : "%");
}

/** `StatisticsPieChartData.Create`. */
export function createPieSlices(distribution: CardDistribution, language: Language): { slices: PieSlice[]; total: number } {
  const counts = distributionCounts(distribution);
  const total = distributionTotal(distribution);
  const slices: PieSlice[] = [];
  let startAngle = -90;
  counts.forEach((count, index) => {
    if (count === 0) return;
    const sweepAngle = (count / total) * 360;
    const label = categoryLabel(index, language);
    slices.push({
      label,
      count,
      color: categoryColors[index],
      path: wedgePath(startAngle, sweepAngle),
      description: `${label}: ${formatCount(count, language)} (${formatPercentage(count, total, language)})`,
    });
    startAngle += sweepAngle;
  });
  return { slices, total };
}

export type ChartPeriod = { label: string; presented: number; axisMaximum: number; description: string };

const granularityKeys: Record<Granularity, string> = {
  daily: "StatisticsGranularityDaily",
  weekly: "StatisticsGranularityWeekly",
  monthly: "StatisticsGranularityMonthly",
};

function formatPeriod(period: { startDate: string; endDate: string }, granularity: Granularity, language: Language): string {
  return granularity === "daily"
    ? formatShortDate(period.startDate, language)
    : `${formatDayMonth(period.startDate, language)} – ${formatDayMonth(period.endDate, language)}`;
}

/** `StatisticsTimelineChartData.Create`: an even axis maximum of at least 2. */
export function createTimelineChart(
  granularity: Granularity,
  periods: Pick<TimelinePeriod, "startDate" | "endDate" | "presented">[],
  language: Language,
): { granularityLabel: string; periods: ChartPeriod[] } {
  const maximumPresented = periods.reduce((maximum, period) => Math.max(maximum, period.presented), 0);
  const axisMaximum = Math.max(2, Math.floor((maximumPresented + 1) / 2) * 2);
  return {
    granularityLabel: text(granularityKeys[granularity], language),
    periods: periods.map((period) => {
      const label = formatPeriod(period, granularity, language);
      return {
        label,
        presented: period.presented,
        axisMaximum,
        description: `${label}, ${formatCount(period.presented, language)} ${text("StatisticsPresentationsLabel", language)}`,
      };
    }),
  };
}

/** Level chart: the presentation periods with card totals as heights. */
export function createLevelTimelineChart(
  granularity: Granularity,
  levelPeriods: LevelPeriod[],
  language: Language,
): ChartPeriod[] {
  return createTimelineChart(
    granularity,
    levelPeriods.map((period) => ({ ...period, presented: distributionTotal(period.distribution) })),
    language,
  ).periods;
}
