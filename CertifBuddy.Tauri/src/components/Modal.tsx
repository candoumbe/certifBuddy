import { useEffect, useRef, type ReactNode } from "react";

/** Modal dialog standing in for the v1 owned `Window.ShowDialog` windows. */
export function Modal({
  title,
  width,
  height,
  onClose,
  children,
}: {
  title: string;
  width: number;
  height?: number;
  onClose: () => void;
  children: ReactNode;
}) {
  const dialog = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);
  close.current = onClose;
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null;
    const onKey = (event: KeyboardEvent) => {
      if (event.key === "Escape") {
        event.stopPropagation();
        close.current();
      }
    };
    window.addEventListener("keydown", onKey, true);
    dialog.current?.querySelector<HTMLElement>("[data-autofocus], input, select, textarea, button:not(.modal-close)")?.focus();
    return () => {
      window.removeEventListener("keydown", onKey, true);
      previous?.focus();
    };
  }, []);
  return (
    <div className="modal-backdrop">
      <div
        ref={dialog}
        className="modal-window"
        role="dialog"
        aria-modal="true"
        aria-label={title}
        style={{ width: `min(${width}px, calc(100vw - 32px))`, height: height ? `min(${height}px, calc(100vh - 32px))` : undefined }}
      >
        <div className="modal-title-bar">
          <span>{title}</span>
          <button className="btn btn-ghost-icon modal-close" aria-label="✕" onClick={() => close.current()}>
            ✕
          </button>
        </div>
        <div className="modal-body">{children}</div>
      </div>
    </div>
  );
}
