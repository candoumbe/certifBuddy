import type { SVGProps } from "react";

/** @magellan/icons outlines (24×24, 1.5 stroke, round caps/joins), from MagellanTokens.xaml. */
const magellan = {
  home: "M2.213 10.538 L12.338 2.438 L22.463 10.538 M10.313 21.338 L10.313 15.938 L14.363 15.938 L14.363 21.338 M4.913 11.888 L4.913 21.338 L19.763 21.338 L19.763 11.888",
  layers:
    "M20.496 11.1 L21.675 11.775 L12.225 17.175 L2.775 11.775 L3.954 11.1 M20.496 15.15 L21.675 15.825 L12.225 21.225 L2.775 15.825 L3.954 15.15 M2.775 7.725 L12.225 2.325 L21.675 7.725 L12.225 13.125 Z",
  chart:
    "M10.65 21.788 L14.7 21.788 L14.7 13.013 L10.65 13.013 Z M2.55 21.788 L6.6 21.788 L6.6 17.063 L2.55 17.063 Z M18.75 21.788 L22.8 21.788 L22.8 8.963 L18.75 8.963 Z M5.925 8.288 L9.3 4.913 L12.675 8.288 L19.425 1.537 M15.375 1.537 L19.425 1.537 L19.425 5.587",
  book: "M20.438 17.85 L20.438 1.65 L6.263 1.65 C5.147 1.65 4.238 2.559 4.238 3.675 L4.238 19.875 M20.438 21.9 L20.438 17.85 L6.263 17.85 C5.147 17.85 4.238 18.759 4.238 19.875 C4.238 20.991 5.147 21.9 6.263 21.9 L20.438 21.9 Z M6.938 17.85 L6.938 4.35 M10.313 11.1 L17.063 11.1 L17.063 6.375 L10.313 6.375 Z",
  library:
    "M3.75 3.75 L7.5 3.75 L7.5 20.25 L3.75 20.25 Z M7.5 6.75 L11.25 6.75 L11.25 20.25 L7.5 20.25 Z M3.75 7.5 L7.5 7.5 M7.5 10.5 L11.25 10.5 M13.125 5.625 L16.75 4.65 L20.775 19.65 L17.15 20.625 Z M1.875 20.25 L22.125 20.25",
  settings:
    "M14.7 11.663 C14.7 13.157 13.494 14.363 12 14.363 C10.506 14.363 9.3 13.157 9.3 11.663 C9.3 10.168 10.506 8.963 12 8.963 C13.494 8.963 14.7 10.168 14.7 11.663 Z M22.125 13.013 L22.125 10.313 L19.218 9.953 C19.038 9.178 18.732 8.441 18.318 7.774 L20.118 5.461 L18.201 3.545 L15.888 5.345 C15.222 4.93 14.484 4.624 13.71 4.445 L13.35 1.537 L10.65 1.537 L10.29 4.445 C9.516 4.624 8.778 4.93 8.112 5.345 L5.799 3.545 L3.882 5.461 L5.682 7.774 C5.268 8.441 4.962 9.178 4.782 9.953 L1.875 10.313 L1.875 13.013 L4.782 13.372 C4.962 14.147 5.268 14.884 5.682 15.551 L3.882 17.864 L5.799 19.78 L8.112 17.98 C8.778 18.395 9.516 18.701 10.29 18.88 L10.65 21.788 L13.35 21.788 L13.71 18.88 C14.484 18.701 15.222 18.395 15.888 17.98 L18.201 19.78 L20.118 17.864 L18.318 15.551 C18.732 14.884 19.038 14.147 19.218 13.372 Z",
};

export type MagellanIconName = keyof typeof magellan;

export function MagellanIcon({ name, ...props }: { name: MagellanIconName } & SVGProps<SVGSVGElement>) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={1.5} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" {...props}>
      <path d={magellan[name]} />
    </svg>
  );
}

/** Equivalents of the Segoe Fluent Icons glyphs used by v1 (not available on macOS/Linux). */
const glyphs = {
  externalLink: "M9 3 H13 V7 M13 3 L7.5 8.5 M11 9.5 V13 H3 V5 H6.5", // E8A7
  search: "M10.5 10.5 L14 14 M11.5 6.5 A5 5 0 1 1 1.5 6.5 A5 5 0 1 1 11.5 6.5", // E721
  close: "M3.5 3.5 L12.5 12.5 M12.5 3.5 L3.5 12.5", // E711
  check: "M2.5 8.5 L6.5 12.5 L13.5 4", // E73E
  add: "M8 2.5 V13.5 M2.5 8 H13.5", // E710
  download: "M8 2 V10.5 M4.5 7 L8 10.5 L11.5 7 M2.5 13.5 H13.5", // E896
  rename: "M2.5 13.5 L3 10.5 L10.5 3 L13 5.5 L5.5 13 Z M9 4.5 L11.5 7", // E8AC
  delete: "M2.5 4 H13.5 M6 4 V2.5 H10 V4 M4 4 L4.75 13.5 H11.25 L12 4 M6.75 6.5 V11 M9.25 6.5 V11", // E74D
  calendar: "M2.5 3.5 H13.5 V13.5 H2.5 Z M2.5 6.5 H13.5 M5 2 V4.5 M11 2 V4.5", // E787
  zoom: "M10.5 10.5 L14 14 M6.5 4.5 V8.5 M4.5 6.5 H8.5 M11.5 6.5 A5 5 0 1 1 1.5 6.5 A5 5 0 1 1 11.5 6.5", // E8A3
  edit: "M2.5 13.5 L3 10.5 L10.5 3 L13 5.5 L5.5 13 Z", // E70F
};

export type GlyphName = keyof typeof glyphs;

export function Glyph({ name, size = 14, ...props }: { name: GlyphName; size?: number } & SVGProps<SVGSVGElement>) {
  return (
    <svg width={size} height={size} viewBox="0 0 16 16" fill="none" stroke="currentColor" strokeWidth={1.25} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" {...props}>
      <path d={glyphs[name]} />
    </svg>
  );
}
