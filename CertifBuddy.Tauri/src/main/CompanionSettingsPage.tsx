import { useEffect, useRef, useState, type KeyboardEvent } from "react";
import { api, showStorageError, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { CharacterPlayer } from "../overlays/CompanionWindow";
import { loadPreset, Storyboard } from "../overlays/avatar";
import { Toggle } from "./ApplicationSettingsPage";

const MINIMUM_SIZE = 50;
const MAXIMUM_SIZE = 200;

/** Same order as `AvatarPresetGrid` in MainWindow.xaml. */
const presets: { id: string; nameKey: string }[] = [
  { id: "preset-owl", nameKey: "AvatarOwlName" },
  { id: "preset-fox", nameKey: "AvatarFoxName" },
  { id: "preset-axolotl", nameKey: "AvatarAxolotlName" },
  { id: "preset-cat", nameKey: "AvatarCatName" },
  { id: "preset-dog", nameKey: "AvatarDogName" },
  { id: "preset-panda", nameKey: "AvatarPandaName" },
  { id: "preset-gibbon", nameKey: "AvatarGibbonName" },
  { id: "preset-chameleon", nameKey: "AvatarChameleonName" },
  { id: "preset-sun", nameKey: "AvatarSunName" },
];

function nameKey(presetId: string): string | null {
  return presets.find((preset) => preset.id === presetId)?.nameKey ?? null;
}

/** Idle `PixelArtCharacterControl` used in the preset cards (84×84). */
function AvatarPreview({ presetId, onError }: { presetId: string; onError: (message: string) => void }) {
  const canvas = useRef<HTMLCanvasElement>(null);
  useEffect(() => {
    if (!canvas.current) return;
    const player = new CharacterPlayer(canvas.current);
    let cancelled = false;
    loadPreset(presetId).then(
      (preset) => {
        if (!cancelled) player.setPreset(preset);
      },
      (error: unknown) => {
        if (!cancelled) onError(error instanceof Error ? error.message : String(error));
      },
    );
    player.play(Storyboard.idle);
    return () => {
      cancelled = true;
      player.dispose();
    };
  }, [presetId, onError]);
  return <canvas ref={canvas} width={32} height={32} className="avatar-preview" aria-hidden="true" />;
}

type SizeKind = "avatar" | "bubble";

/** One `SizeRow`: label, numeric field, slider and validation message. */
function SizeRow({
  label,
  shortLabel,
  value,
  onCommit,
}: {
  label: string;
  shortLabel: string;
  value: number;
  onCommit: (value: number) => void;
}) {
  const { t, f } = useI18n();
  const [text, setText] = useState(String(value));
  const [validation, setValidation] = useState<string | null>(null);

  useEffect(() => setText(String(value)), [value]);

  function commitText() {
    const trimmed = text.trim();
    if (!/^[0-9]+$/.test(trimmed)) {
      setText(String(value));
      setValidation(t("SizeInvalidNumber"));
      return;
    }
    const typed = Number(trimmed);
    const clamped = Math.min(Math.max(typed, MINIMUM_SIZE), MAXIMUM_SIZE);
    setValidation(clamped !== typed ? f("SizeAdjusted", clamped) : null);
    setText(String(clamped));
    if (clamped !== value) onCommit(clamped);
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    switch (event.key) {
      case "Enter":
        commitText();
        event.currentTarget.select();
        event.preventDefault();
        break;
      case "Escape":
        setText(String(value));
        setValidation(null);
        event.currentTarget.select();
        event.preventDefault();
        break;
      case "ArrowUp":
      case "ArrowDown": {
        commitText();
        const next = Math.min(Math.max(value + (event.key === "ArrowUp" ? 1 : -1), MINIMUM_SIZE), MAXIMUM_SIZE);
        if (next !== value) onCommit(next);
        event.currentTarget.select();
        event.preventDefault();
        break;
      }
    }
  }

  return (
    <div className="size-row">
      <span className="body-text" style={{ fontWeight: 600 }}>
        {shortLabel}
      </span>
      <span className="size-row-field">
        <input
          className="input"
          style={{ width: 56, textAlign: "right" }}
          maxLength={3}
          inputMode="numeric"
          aria-label={f("SizeValueFieldName", label)}
          value={text}
          onChange={(event) => setText(event.target.value.replace(/[^0-9]/g, ""))}
          onFocus={(event) => event.currentTarget.select()}
          onBlur={commitText}
          onKeyDown={onKeyDown}
        />
        <span className="body-text" style={{ marginLeft: 6 }}>
          %
        </span>
      </span>
      <input
        className="slider size-row-slider"
        type="range"
        min={MINIMUM_SIZE}
        max={MAXIMUM_SIZE}
        step={1}
        aria-label={label}
        value={value}
        style={{ ["--value" as string]: `${((value - MINIMUM_SIZE) / (MAXIMUM_SIZE - MINIMUM_SIZE)) * 100}%` }}
        onChange={(event) => {
          setValidation(null);
          onCommit(Number(event.target.value));
        }}
      />
      {validation && (
        <p className="validation-text size-row-validation" aria-live="polite">
          {validation}
        </p>
      )}
    </div>
  );
}

/** Port of the companion settings page (`CompanionSettingsPageContent`, `MainWindow.Avatar`). */
export function CompanionSettingsPage({ snapshot }: { snapshot: Snapshot }) {
  const { t, f, language } = useI18n();
  const settings = snapshot.settings;
  const [status, setStatus] = useState<string | null>(null);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const errorHandlers = useRef(new Map<string, (message: string) => void>());

  function errorHandler(presetId: string) {
    let handler = errorHandlers.current.get(presetId);
    if (!handler) {
      handler = (message: string) => setErrors((current) => ({ ...current, [presetId]: message }));
      errorHandlers.current.set(presetId, handler);
    }
    return handler;
  }

  const activeKey = nameKey(snapshot.avatarPresetId);
  const currentStatus =
    status ?? (activeKey && !errors[snapshot.avatarPresetId] ? f("AvatarCurrentSelection", t(activeKey)) : t("AvatarCurrentSelectionUnavailable"));
  const questionDisplayed = snapshot.prompt !== null;

  async function save(patch: Parameters<typeof api.updateSettings>[0]) {
    try {
      await api.updateSettings(patch);
      return true;
    } catch (error) {
      await showStorageError("PreferencesFailure", error, language);
      return false;
    }
  }

  async function applyPreset(presetId: string) {
    if (presetId === snapshot.avatarPresetId) return;
    try {
      await loadPreset(presetId);
    } catch (error) {
      setStatus(f("AvatarSelectionLoadFailure", error instanceof Error ? error.message : String(error)));
      return;
    }
    try {
      await api.updateSettings({ avatarPresetId: presetId });
      const key = nameKey(presetId);
      setStatus(key ? f("AvatarSelectionApplied", t(key)) : null);
    } catch (error) {
      setStatus(t("AvatarSelectionSaveFailed"));
      await showStorageError("PreferencesFailure", error, language);
    }
  }

  return (
    <div className="page">
      <div className="page-body">
        <h1 className="page-title">{t("SettingsCompanionTitle")}</h1>
        <p className="page-subtitle page-subtitle-gap">{t("SettingsCompanionSubtitle")}</p>

        <section className="card" style={{ marginTop: 24 }}>
          <div className="row" style={{ alignItems: "center", flexWrap: "nowrap" }}>
            <h2 className="section-heading" style={{ flex: 1 }}>
              {t("AvatarSizeHeading")}
            </h2>
            <button
              className="btn btn-secondary btn-small"
              disabled={questionDisplayed}
              title={t(questionDisplayed ? "BubblePreviewUnavailable" : "BubblePreviewHint")}
              onClick={() => void api.setBubblePreview(!snapshot.bubblePreview)}
            >
              {t(snapshot.bubblePreview ? "BubblePreviewHide" : "BubblePreviewShow")}
            </button>
          </div>
          <div className="size-rows">
            {(["avatar", "bubble"] as SizeKind[]).map((kind) => (
              <SizeRow
                key={kind}
                label={t(kind === "avatar" ? "AvatarSizeLabel" : "BubbleSizeLabel")}
                shortLabel={t(kind === "avatar" ? "AvatarSizeShortLabel" : "BubbleSizeShortLabel")}
                value={kind === "avatar" ? settings.avatarSizePercent : settings.bubbleSizePercent}
                onCommit={(value) => void save(kind === "avatar" ? { avatarSizePercent: value } : { bubbleSizePercent: value })}
              />
            ))}
          </div>
        </section>

        <section className="card" style={{ marginTop: 24 }}>
          <h2 className="section-heading">{t("AvatarPresetsHeading")}</h2>
          <p className="secondary-text" style={{ marginTop: 6 }} aria-live="polite">
            {currentStatus}
          </p>
          <div className="avatar-grid" role="radiogroup" aria-label={t("AvatarPresetsHeading")}>
            {presets.map((preset) => {
              const selected = preset.id === snapshot.avatarPresetId;
              const error = errors[preset.id];
              return (
                <button
                  key={preset.id}
                  role="radio"
                  aria-checked={selected}
                  aria-label={t(preset.nameKey)}
                  className="option-card avatar-option"
                  disabled={!!error}
                  onClick={() => void applyPreset(preset.id)}
                >
                  <AvatarPreview presetId={preset.id} onError={errorHandler(preset.id)} />
                  <span className="body-text" style={{ marginTop: 8, fontWeight: 600 }}>
                    {t(preset.nameKey)}
                  </span>
                  {selected && <span className="caption avatar-current">{t("AvatarCurrentPreset")}</span>}
                  {error && (
                    <span className="validation-text" style={{ marginTop: 6, maxWidth: 210 }}>
                      {f("AvatarPreviewFailure", error)}
                    </span>
                  )}
                </button>
              );
            })}
          </div>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("CompanionBehaviorHeading")}</h2>
          <div style={{ marginTop: 12 }}>
            <Toggle
              checked={settings.companionWanderingEnabled}
              label={t("CompanionWandering")}
              onChange={(value) => void save({ companionWanderingEnabled: value })}
            />
          </div>
          <div style={{ marginTop: 12 }}>
            <Toggle
              checked={!settings.autoHideCompanionAfterSeries}
              label={t("CompanionStayVisible")}
              onChange={(value) => void save({ autoHideCompanionAfterSeries: !value })}
            />
          </div>
          <p className="caption" style={{ marginTop: 8 }}>
            {t("CompanionStayVisibleHelp")}
          </p>
          <p className="caption" style={{ marginTop: 16 }}>
            {t("CompanionPositionInfo")}
          </p>
        </section>
      </div>
    </div>
  );
}
