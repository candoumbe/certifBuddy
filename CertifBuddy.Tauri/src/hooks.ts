import { useEffect, useMemo, useState } from "react";
import { listen } from "@tauri-apps/api/event";
import { api, type Snapshot } from "./api";
import { createI18n, type I18n } from "./i18n";

/** Latest controller state, pushed by the backend after every change and every second. */
export function useSnapshot(): Snapshot | null {
  const [snapshot, setSnapshot] = useState<Snapshot | null>(null);
  useEffect(() => {
    let disposed = false;
    const unlisten = listen<Snapshot>("snapshot", (event) => {
      if (!disposed) setSnapshot(event.payload);
    });
    void api.snapshot().then((value) => {
      if (!disposed) setSnapshot((current) => current ?? value);
    });
    return () => {
      disposed = true;
      void unlisten.then((stop) => stop());
    };
  }, []);
  return snapshot;
}

function systemPrefersDark(): boolean {
  return window.matchMedia("(prefers-color-scheme: dark)").matches;
}

/** Applies the Magellan scheme: `system` follows the OS app mode, like `ThemePreference`. */
export function useTheme(preference: Snapshot["theme"] | undefined): void {
  const [systemDark, setSystemDark] = useState(systemPrefersDark);
  useEffect(() => {
    const query = window.matchMedia("(prefers-color-scheme: dark)");
    const update = () => setSystemDark(query.matches);
    query.addEventListener("change", update);
    return () => query.removeEventListener("change", update);
  }, []);
  useEffect(() => {
    const dark = preference === "dark" || (preference !== "light" && systemDark);
    document.documentElement.dataset.theme = dark ? "dark" : "light";
  }, [preference, systemDark]);
}

export function useSnapshotI18n(snapshot: Snapshot | null): I18n {
  const language = snapshot?.language ?? "fr";
  const avatar = snapshot?.avatarPresetId ?? null;
  return useMemo(() => createI18n(language, avatar), [language, avatar]);
}

/** True while Alt is held, to underline access keys like WPF. */
export function useAltPressed(): boolean {
  const [pressed, setPressed] = useState(false);
  useEffect(() => {
    const down = (event: KeyboardEvent) => setPressed(event.altKey);
    const up = (event: KeyboardEvent) => setPressed(event.altKey);
    const blur = () => setPressed(false);
    window.addEventListener("keydown", down);
    window.addEventListener("keyup", up);
    window.addEventListener("blur", blur);
    return () => {
      window.removeEventListener("keydown", down);
      window.removeEventListener("keyup", up);
      window.removeEventListener("blur", blur);
    };
  }, []);
  return pressed;
}
