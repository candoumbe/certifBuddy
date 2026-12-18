import { useEffect, useRef, useState, type MouseEvent } from "react";
import { useI18n, type Language } from "../../i18n";
import { useHoverTooltip } from "./HoverTooltip";
import {
  categoryColors,
  categoryLabel,
  cumulativeCounts,
  distributionCounts,
  formatCount,
  formatDecimal,
  roundHalfEven,
  type ChartPeriod,
} from "./chartData";
import type { LevelPeriod } from "./types";

// Geometry of `StatisticsTimelineLineChart`.
const leftMargin = 46;
const rightMargin = 12;
const topMargin = 14;
const bottomMargin = 42;
const chartHeight = 232;
const labelFontSize = 11;

let measureContext: CanvasRenderingContext2D | null = null;

function measureLabel(text: string): number {
  measureContext ??= document.createElement("canvas").getContext("2d");
  if (!measureContext) return text.length * labelFontSize * 0.55;
  const family = getComputedStyle(document.body).getPropertyValue("--font-body") || "Inter, sans-serif";
  measureContext.font = `${labelFontSize}px ${family}`;
  return measureContext.measureText(text).width;
}

type Point = [number, number];

function polyline(points: Point[]): string {
  return points.map(([x, y], index) => `${index === 0 ? "M" : "L"} ${x} ${y}`).join(" ");
}

/** The hovered period text: presentations, or the level distribution when levels are drawn. */
function tooltipText(periods: ChartPeriod[], levelPeriods: LevelPeriod[] | null, index: number, language: Language): string {
  if (!levelPeriods || levelPeriods.length === 0) return periods[index].description;
  const counts = distributionCounts(levelPeriods[index].distribution);
  return [
    periods[index].label,
    ...counts.map((count, category) => `${categoryLabel(category, language)}: ${formatCount(count, language)}`),
  ].join("\n");
}

/**
 * Port of `StatisticsTimelineLineChart`: a straight-segment presentation curve with a soft area,
 * or stacked card-level areas when `levelPeriods` is provided.
 */
export function TimelineLineChart({
  periods,
  levelPeriods = null,
  ariaLabel,
}: {
  periods: ChartPeriod[];
  levelPeriods?: LevelPeriod[] | null;
  ariaLabel: string;
}) {
  const { language } = useI18n();
  const hostRef = useRef<HTMLDivElement>(null);
  const [width, setWidth] = useState(600);
  const { tooltip, show, hide } = useHoverTooltip();

  useEffect(() => {
    const host = hostRef.current;
    if (!host) return;
    const observer = new ResizeObserver(() => setWidth(host.clientWidth));
    observer.observe(host);
    setWidth(host.clientWidth);
    return () => observer.disconnect();
  }, []);

  const plotWidth = Math.max(0, width - leftMargin - rightMargin);
  const plotHeight = Math.max(0, chartHeight - topMargin - bottomMargin);
  const left = leftMargin;
  const right = left + plotWidth;
  const top = topMargin;
  const bottom = top + plotHeight;
  const count = periods.length;
  const drawable = count > 0 && plotWidth > 0 && plotHeight > 0;
  const maximum = Math.max(1, ...periods.map((period) => period.axisMaximum));
  const xAt = (index: number) => (count === 1 ? left + plotWidth / 2 : left + (plotWidth * index) / (count - 1));

  function onMouseMove(event: MouseEvent<SVGSVGElement>) {
    const bounds = event.currentTarget.getBoundingClientRect();
    const x = event.clientX - bounds.left;
    const y = event.clientY - bounds.top;
    if (!drawable || x < left || x > left + plotWidth || y < top || y > top + plotHeight) {
      hide();
      return;
    }
    const index = count === 1 ? 0 : roundHalfEven(((x - left) / plotWidth) * (count - 1));
    show(tooltipText(periods, levelPeriods, index, language), event);
  }

  const gridLines = [0, 1, 2, 3, 4].map((tick) => {
    const y = top + (plotHeight * tick) / 4;
    const value = (maximum * (4 - tick)) / 4;
    return (
      <g key={tick}>
        <line x1={left} y1={y} x2={right} y2={y} className="statistics-chart-grid" strokeWidth={0.7} />
        <text x={left - 8} y={y} className="statistics-chart-label" textAnchor="end" dominantBaseline="central">
          {formatDecimal(value, language, { min: 0, max: 1 })}
        </text>
      </g>
    );
  });

  let labelCount = Math.min(count, Math.min(6, Math.max(2, Math.trunc(plotWidth / 95))));
  if (count === 1) labelCount = 1;
  const labelIndexes = [
    ...new Set(
      Array.from({ length: labelCount }, (_, index) =>
        labelCount === 1 ? 0 : roundHalfEven((index * (count - 1)) / (labelCount - 1)),
      ),
    ),
  ];
  const periodLabels = labelIndexes.map((index) => {
    const label = periods[index].label;
    const textWidth = measureLabel(label);
    const x = Math.min(Math.max(xAt(index) - textWidth / 2, left), Math.max(left, left + plotWidth - textWidth));
    return (
      <text key={index} x={x} y={bottom + 9} className="statistics-chart-label" dominantBaseline="text-before-edge">
        {label}
      </text>
    );
  });

  let series;
  if (levelPeriods && levelPeriods.length > 0) {
    const cumulative = levelPeriods.map((period) => cumulativeCounts(period.distribution));
    const position = (index: number, category: number): Point => [
      xAt(index),
      bottom - (plotHeight * (category < 0 ? 0 : cumulative[index][category])) / maximum,
    ];
    const indexes = levelPeriods.map((_, index) => index);
    series = categoryColors.map((color, category) => {
      const area = [
        position(0, category - 1),
        ...indexes.map((index) => position(index, category)),
        ...[...indexes].reverse().map((index) => position(index, category - 1)),
      ];
      const line = indexes.map((index) => position(index, category));
      return (
        <g key={category}>
          <path d={`${polyline(area)} Z`} style={{ fill: color }} opacity={0.35} />
          <path d={polyline(line)} style={{ stroke: color }} fill="none" strokeWidth={2} />
          {levelPeriods.length === 1 && <circle cx={line[0][0]} cy={line[0][1]} r={3} style={{ fill: color }} />}
        </g>
      );
    });
  } else {
    const points: Point[] = periods.map((period, index) => [xAt(index), bottom - (plotHeight * period.presented) / maximum]);
    series = (
      <g>
        {points.length > 1 && (
          <path
            d={`${polyline([[points[0][0], bottom], ...points, [points[points.length - 1][0], bottom]])} Z`}
            className="statistics-chart-series-fill"
            opacity={0.12}
          />
        )}
        <path
          d={polyline(points)}
          className="statistics-chart-series-line"
          fill="none"
          strokeWidth={2.5}
          strokeLinecap="round"
          strokeLinejoin="round"
        />
        {points.map(([x, y], index) => (
          <g key={index}>
            <circle cx={x} cy={y} r={4.5} className="statistics-chart-point-halo" />
            <circle cx={x} cy={y} r={3} className="statistics-chart-point" />
          </g>
        ))}
      </g>
    );
  }

  return (
    <div ref={hostRef} className="statistics-line-chart">
      <svg
        width={width}
        height={chartHeight}
        role="img"
        aria-label={ariaLabel}
        onMouseMove={onMouseMove}
        onMouseLeave={hide}
      >
        <rect x={0} y={0} width={width} height={chartHeight} fill="transparent" />
        {drawable && (
          <>
            {gridLines}
            {series}
            {periodLabels}
          </>
        )}
      </svg>
      {tooltip}
    </div>
  );
}
