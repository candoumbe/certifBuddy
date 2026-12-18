import { createContext, Fragment, useContext, type ReactNode } from "react";
import catalog from "./uiText.json";

export type Language = "fr" | "en";

type Entry = { fr: string; en: string };
const texts = catalog.texts as Record<string, Entry>;
const avatarTexts = catalog.avatarTexts as Record<string, Record<string, Entry>>;

export function text(key: string, language: Language, avatarPresetId?: string | null): string {
  const entry = texts[key];
  if (!entry) throw new Error(`Unknown UI text: ${key}.`);
  const override = avatarPresetId ? avatarTexts[avatarPresetId]?.[key] : undefined;
  return (override ?? entry)[language];
}

function formatArgument(value: unknown, language: Language): string {
  if (typeof value === "number" && !Number.isInteger(value)) {
    return value.toLocaleString(language === "en" ? "en-US" : "fr-FR");
  }
  return String(value);
}

/** `string.Format` with the `{0}` placeholders used by v1 texts. */
export function format(key: string, language: Language, ...args: unknown[]): string {
  return text(key, language).replace(/\{(\d+)\}/g, (match, index: string) =>
    Number(index) < args.length ? formatArgument(args[Number(index)], language) : match,
  );
}

/** Removes the WPF access-key marker (`_`). */
export function plain(label: string): string {
  return label.replace("_", "");
}

export function accessKey(label: string): string | null {
  const index = label.indexOf("_");
  return index >= 0 && index < label.length - 1 ? label[index + 1].toLowerCase() : null;
}

/** Renders a label with its access key underlined while Alt is held, like WPF. */
export function AccessText({ label, showKeys }: { label: string; showKeys: boolean }): ReactNode {
  const index = label.indexOf("_");
  if (index < 0 || index === label.length - 1) return label;
  return (
    <Fragment>
      {label.slice(0, index)}
      <span className={showKeys ? "access-key" : undefined}>{label[index + 1]}</span>
      {label.slice(index + 2)}
    </Fragment>
  );
}

export type I18n = {
  language: Language;
  avatarPresetId: string | null;
  t: (key: string) => string;
  f: (key: string, ...args: unknown[]) => string;
};

export function createI18n(language: Language, avatarPresetId: string | null = null): I18n {
  return {
    language,
    avatarPresetId,
    t: (key) => text(key, language, avatarPresetId),
    f: (key, ...args) => format(key, language, ...args),
  };
}

export const I18nContext = createContext<I18n>(createI18n("fr"));

export function useI18n(): I18n {
  return useContext(I18nContext);
}
