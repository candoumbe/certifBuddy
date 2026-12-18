import { useState, type MouseEvent, type ReactNode } from "react";

type TooltipState = { text: string; x: number; y: number } | null;

/** WPF-like hover tooltip (inverse Magellan bubble) placed below and right of the pointer. */
export function useHoverTooltip(): {
  tooltip: ReactNode;
  show: (text: string | null, event: MouseEvent) => void;
  hide: () => void;
  bind: (text: string) => {
    onMouseEnter: (event: MouseEvent) => void;
    onMouseMove: (event: MouseEvent) => void;
    onMouseLeave: () => void;
  };
} {
  const [state, setState] = useState<TooltipState>(null);
  const show = (text: string | null, event: MouseEvent) =>
    setState(text === null ? null : { text, x: event.clientX + 14, y: event.clientY + 18 });
  const hide = () => setState(null);
  return {
    tooltip: state && (
      <div className="tooltip statistics-tooltip" role="tooltip" style={{ left: state.x, top: state.y }}>
        {state.text}
      </div>
    ),
    show,
    hide,
    bind: (text) => ({
      onMouseEnter: (event) => show(text, event),
      onMouseMove: (event) => show(text, event),
      onMouseLeave: hide,
    }),
  };
}
