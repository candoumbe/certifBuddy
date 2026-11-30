/** Stair-stepped pixel landscape used as the desktop wallpaper (generated, no image asset). */
const WIDTH = 160;
const HEIGHT = 100;

function steppedHills({ base, amplitude, frequency, phase, step }) {
  let path = `M0 ${HEIGHT}`;
  for (let x = 0; x <= WIDTH; x += step) {
    const y = Math.round(base - amplitude * (Math.sin(x * frequency + phase) * 0.6 + Math.sin(x * frequency * 2.3 + phase * 1.7) * 0.4));
    path += ` L${x} ${y} L${Math.min(x + step, WIDTH)} ${y}`;
  }
  return `${path} L${WIDTH} ${HEIGHT} Z`;
}

function steppedDisc(cx, cy, radius) {
  const rows = [];
  for (let dy = -radius; dy <= radius; dy += 1) {
    const half = Math.round(Math.sqrt(radius * radius - dy * dy));
    rows.push({ x: cx - half, y: cy + dy, width: half * 2 });
  }
  return rows;
}

const BACK_HILLS = steppedHills({ base: 64, amplitude: 9, frequency: 0.05, phase: 1.2, step: 4 });
const MID_HILLS = steppedHills({ base: 76, amplitude: 7, frequency: 0.07, phase: 3.4, step: 3 });
const FRONT_HILLS = steppedHills({ base: 88, amplitude: 4, frequency: 0.09, phase: 0.4, step: 2 });
const SUN = steppedDisc(30, 30, 8);

// Each cloud is three stacked pixel rows: a small crown, a body and a wide base.
function pixelCloud(x, y, size) {
  return [
    { x: x + size, y, width: size * 2 },
    { x: x + Math.round(size / 2), y: y + 1, width: size * 3 },
    { x, y: y + 2, width: size * 4 },
  ];
}

const CLOUDS = [...pixelCloud(130, 12, 4), ...pixelCloud(140, 30, 3), ...pixelCloud(6, 48, 3)];

export function Wallpaper() {
  return (
    <div className="wallpaper" aria-hidden="true">
      <svg viewBox={`0 0 ${WIDTH} ${HEIGHT}`} preserveAspectRatio="xMidYMax slice" shapeRendering="crispEdges">
        <rect width={WIDTH} height={HEIGHT} fill="#3a60d6" />
        <g className="wallpaper-sun">
          {SUN.map((row) => <rect key={row.y} x={row.x} y={row.y} width={row.width} height="1" fill="#ffc33c" />)}
        </g>
        <g className="wallpaper-clouds" fill="#ffffff" opacity="0.3">
          {CLOUDS.map(({ x, y, width }) => <rect key={`${x}-${y}`} x={x} y={y} width={width} height="1" />)}
        </g>
        <path className="wallpaper-back" d={BACK_HILLS} fill="#2d4fc4" />
        <path className="wallpaper-mid" d={MID_HILLS} fill="#203aa3" />
        <path className="wallpaper-front" d={FRONT_HILLS} fill="#14256f" />
      </svg>
    </div>
  );
}
