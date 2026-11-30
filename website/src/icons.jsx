/**
 * Pixel-art desktop icons drawn from 16×16 character maps, so they match the companion sprites
 * without shipping any external image.
 */
const PALETTE = {
  K: '#1b1f3b',
  Y: '#ffc33c',
  y: '#e8a425',
  B: '#2543b9',
  b: '#6f9bf7',
  W: '#ffffff',
  G: '#c3cadc',
  N: '#3fa37a',
};

const ICON_MAPS = {
  notepad: [
    '................',
    '..KKKKKKKKKK....',
    '..KWWWWWWWWKK...',
    '..KWBBBBBWWKWK..',
    '..KWWWWWWWWKKKK.',
    '..KWGGGGGGGGGWK.',
    '..KWWWWWWWWWWWK.',
    '..KWGGGGGGGGWWK.',
    '..KWWWWWWWWWWWK.',
    '..KWGGGGGGGGGWK.',
    '..KWWWWWWWWWWWK.',
    '..KWGGGGGWWWWWK.',
    '..KWWWWWWWWWWWK.',
    '..KKKKKKKKKKKKK.',
    '................',
    '................',
  ],
  picture: [
    '................',
    '................',
    '.KKKKKKKKKKKKKK.',
    '.KbbbbbbbbbbbbK.',
    '.KbbbbbbbbbYYbK.',
    '.KbbbbbbbbbYYbK.',
    '.KbbbbbbbbbbbbK.',
    '.KbbbbNbbbbbbbK.',
    '.KbbbNNNbbbbbbK.',
    '.KbbNNNNNbbNbbK.',
    '.KbNNNNNNNNNNbK.',
    '.KNNNNNNNNNNNNK.',
    '.KKKKKKKKKKKKKK.',
    '................',
    '................',
    '................',
  ],
  shield: [
    '................',
    '.......KK.......',
    '.....KKBBKK.....',
    '...KKBBBBBBKK...',
    '...KBBBBBBBBK...',
    '...KBBBBBBBBK...',
    '...KBBBBBBWBK...',
    '...KBBBBBWWBK...',
    '...KBWBBWWBBK...',
    '...KBWWWWBBBK...',
    '....KBWWBBBK....',
    '.....KBBBBK.....',
    '......KBBK......',
    '.......KK.......',
    '................',
    '................',
  ],
  help: [
    '................',
    '.KKKKKKKKKKKKKK.',
    '.KWWWWWWWWWWWWK.',
    '.KWWWWBBBBWWWWK.',
    '.KWWWBBWWBBWWWK.',
    '.KWWWWWWWBBWWWK.',
    '.KWWWWWWBBWWWWK.',
    '.KWWWWWBBWWWWWK.',
    '.KWWWWWWWWWWWWK.',
    '.KWWWWWBBWWWWWK.',
    '.KWWWWWWWWWWWWK.',
    '.KKKKKWWKKKKKKK.',
    '.....KWK........',
    '.....KK.........',
    '................',
    '................',
  ],
  installer: [
    '................',
    '....KKKKKKKK....',
    '...KYYYYYYYYK...',
    '..KYYYYYYYYYYK..',
    '.KKKKKKKKKKKKKK.',
    '.KyyyyyyBByyyyK.',
    '.KyyyyyyBByyyyK.',
    '.KyyyyyyBByyyyK.',
    '.KyyyyBBBBBByyK.',
    '.KyyyyyBBBByyyK.',
    '.KyyyyyyBByyyyK.',
    '.KyyyyyyyyyyyyK.',
    '.KKKKKKKKKKKKKK.',
    '................',
    '................',
    '................',
  ],
};

function toRuns(map) {
  const runs = [];
  map.forEach((row, y) => {
    let x = 0;
    while (x < row.length) {
      const key = row[x];
      let length = 1;
      while (row[x + length] === key) length += 1;
      if (key !== '.') runs.push({ x, y, length, fill: PALETTE[key] });
      x += length;
    }
  });
  return runs;
}

const RUNS = Object.fromEntries(Object.entries(ICON_MAPS).map(([name, map]) => [name, toRuns(map)]));

export function PixelIcon({ name, className = '' }) {
  return (
    <svg className={`pixel-icon ${className}`.trim()} viewBox="0 0 16 16" shapeRendering="crispEdges" aria-hidden="true">
      {RUNS[name].map((run) => (
        <rect key={`${run.x}-${run.y}`} x={run.x} y={run.y} width={run.length} height="1" fill={run.fill} />
      ))}
    </svg>
  );
}

export function WindowsMark() {
  return (
    <svg aria-hidden="true" viewBox="0 0 16 16" fill="currentColor">
      <path d="M1.5 2.3 7 1.5v5.6H1.5V2.3Zm6.5-.9 6.5-.9v6.6H8V1.4ZM1.5 8.2H7v5.6l-5.5-.8V8.2Zm6.5 0h6.5v6.6L8 13.9V8.2Z" />
    </svg>
  );
}

export function DownloadIcon() {
  return (
    <svg aria-hidden="true" viewBox="0 0 20 20" fill="none">
      <path d="M10 3v10m0 0-4-4m4 4 4-4M4 16.5h12" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

export function ArrowRight() {
  return (
    <svg aria-hidden="true" viewBox="0 0 20 20" fill="none">
      <path d="M3.5 10h12m-5-5 5 5-5 5" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

export function Check() {
  return (
    <svg aria-hidden="true" viewBox="0 0 16 16" fill="none">
      <path d="m3.3 8.2 3.1 3.1 6.4-6.6" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}

export function RatingIcon({ type }) {
  const paths = {
    retry: 'M4 5.5h8.5a3 3 0 0 1 0 6H8m0 0 2.5-2.5M8 11.5 10.5 14',
    hard: 'M4 12.5c1.2-3.1 2.4-4.7 3.8-4.7 1.2 0 1.8 1.6 2.8 1.6s1.5-1.6 2.6-1.6',
    good: 'm4 8.5 3.3 3.2L13 5.8',
    easy: 'M4 10h9m-3.5-3.5L13 10l-3.5 3.5',
  };

  return (
    <svg aria-hidden="true" viewBox="0 0 16 16" fill="none">
      <path d={paths[type]} stroke="currentColor" strokeWidth="1.4" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
