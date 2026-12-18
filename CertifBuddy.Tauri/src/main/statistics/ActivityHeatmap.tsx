import { useI18n } from "../../i18n";
import { useHoverTooltip } from "./HoverTooltip";
import { formatCount, formatShortDate } from "./chartData";
import type { ActivityDay } from "./types";

const scale = [0, 1, 2, 3, 4] as const;

function levelColor(level: number): string {
  return `var(--MagellanActivityLevel${level}Brush)`;
}

/** `StatisticsActivityHeatmapData` view: 52 Monday-first week columns with a Less/More legend. */
export function ActivityHeatmap({ days }: { days: ActivityDay[] }) {
  const { t, f, language } = useI18n();
  const { tooltip, bind } = useHoverTooltip();
  const weeks = Array.from({ length: Math.ceil(days.length / 7) }, (_, week) => days.slice(week * 7, week * 7 + 7));
  return (
    <div className="statistics-heatmap">
      <div className="statistics-heatmap-weeks">
        {weeks.map((week, index) => (
          <div key={index} className="statistics-heatmap-week">
            {week.map((day) => {
              const description = f(
                "StatisticsActivityDayTooltip",
                formatShortDate(day.date, language),
                formatCount(day.reviews, language),
              );
              return (
                <div
                  key={day.date}
                  className="statistics-heatmap-day"
                  style={{ background: levelColor(day.level) }}
                  role="img"
                  aria-label={description}
                  {...bind(description)}
                />
              );
            })}
          </div>
        ))}
      </div>
      <div className="statistics-heatmap-legend">
        <span className="caption" style={{ marginRight: 6 }}>
          {t("StatisticsActivityLess")}
        </span>
        {scale.map((level) => (
          <span key={level} className="statistics-heatmap-legend-swatch" style={{ background: levelColor(level) }} />
        ))}
        <span className="caption" style={{ marginLeft: 6 }}>
          {t("StatisticsActivityMore")}
        </span>
      </div>
      {tooltip}
    </div>
  );
}
