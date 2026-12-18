import { useHoverTooltip } from "./HoverTooltip";
import type { PieSlice } from "./chartData";

/** `StatisticsCardDistributionChart`: a 128 px pie (100×100 geometry) and its legend. */
export function CardDistributionChart({ slices }: { slices: PieSlice[] }) {
  const { tooltip, bind } = useHoverTooltip();
  return (
    <div className="statistics-pie">
      <svg width={128} height={128} viewBox="0 0 100 100">
        {slices.map((slice) => {
          const props = {
            style: { fill: slice.color },
            className: "statistics-pie-slice",
            strokeWidth: 1.5,
            role: "img",
            "aria-label": slice.description,
            ...bind(slice.description),
          };
          return slice.path === null ? (
            <circle key={slice.label} cx={50} cy={50} r={48} {...props} />
          ) : (
            <path key={slice.label} d={slice.path} {...props} />
          );
        })}
      </svg>
      <div className="statistics-pie-legend">
        {slices.map((slice) => (
          <div key={slice.label} className="statistics-pie-legend-item" aria-label={slice.description}>
            <span className="statistics-swatch" style={{ background: slice.color, marginRight: 10 }} />
            <span className="body-text">{slice.description}</span>
          </div>
        ))}
      </div>
      {tooltip}
    </div>
  );
}
