import { useEffect, useRef, useState, type ReactNode } from "react";
import { invoke } from "@tauri-apps/api/core";
import { listen } from "@tauri-apps/api/event";

export type BubbleLayout = { side: "right" | "left"; tailOffset: number; zoom: number };

/** Placement pushed by the native side (`PlaceNextTo`), with the initial value fetched on mount. */
export function useBubbleLayout(): BubbleLayout {
  const [layout, setLayout] = useState<BubbleLayout>({ side: "right", tailOffset: 0, zoom: 1 });
  useEffect(() => {
    let disposed = false;
    const stop = listen<BubbleLayout>("bubble-layout", (event) => setLayout(event.payload));
    void invoke<BubbleLayout | null>("bubble_layout").then((value) => {
      if (!disposed && value) setLayout(value);
    });
    return () => {
      disposed = true;
      void stop.then((unlisten) => unlisten());
    };
  }, []);
  return layout;
}

function Tail({ side, offset }: { side: "left" | "right"; offset: number }) {
  return (
    <svg
      className={`bubble-tail bubble-tail-${side}`}
      width="13"
      height="21"
      viewBox="-0.5 -0.5 13 21"
      style={{ transform: `translateY(${offset}px)` }}
      aria-hidden="true"
    >
      <path d={side === "left" ? "M 12,0 L 0,10 L 12,20 Z" : "M 0,0 L 12,10 L 0,20 Z"} />
    </svg>
  );
}

/**
 * Bubble with its tail pointing at the companion (`TailLeft`/`TailRight`). The rendered height is
 * reported to the native side, which sizes the window like `SizeToContent="Height"`.
 */
export function Bubble({ layout, width, className, children }: { layout: BubbleLayout; width: number; className?: string; children: ReactNode }) {
  const root = useRef<HTMLDivElement>(null);
  useEffect(() => {
    const element = root.current;
    if (!element) return;
    let last = 0;
    const report = () => {
      const height = element.getBoundingClientRect().height;
      if (height > 0 && Math.abs(height - last) > 0.5) {
        last = height;
        void invoke("bubble_height", { height });
      }
    };
    const observer = new ResizeObserver(report);
    observer.observe(element);
    report();
    return () => observer.disconnect();
  }, []);
  return (
    <div ref={root} className={`bubble ${className ?? ""}`} style={{ width, zoom: layout.zoom }}>
      {layout.side === "right" && <Tail side="left" offset={layout.tailOffset} />}
      {children}
      {layout.side === "left" && <Tail side="right" offset={layout.tailOffset} />}
    </div>
  );
}
