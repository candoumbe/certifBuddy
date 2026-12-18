import { useEffect, useState } from "react";
import { api, showMessage, showStorageError, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { invoke } from "@tauri-apps/api/core";

export function Toggle({
  checked,
  label,
  onChange,
  disabled,
}: {
  checked: boolean;
  label: string;
  onChange: (value: boolean) => void;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      role="switch"
      className="toggle"
      aria-checked={checked}
      aria-label={label}
      disabled={disabled}
      onClick={() => onChange(!checked)}
    >
      <span className="toggle-content body-text" style={{ fontWeight: 500 }}>
        {label}
      </span>
      <span className="toggle-track">
        <span className="toggle-thumb" />
      </span>
    </button>
  );
}

export function ApplicationSettingsPage({ snapshot }: { snapshot: Snapshot }) {
  const { t, language } = useI18n();
  const settings = snapshot.settings;
  const [version, setVersion] = useState("");
  const [checking, setChecking] = useState(false);

  useEffect(() => {
    void api.applicationVersion().then(setVersion);
  }, []);

  async function save(patch: Parameters<typeof api.updateSettings>[0]) {
    try {
      await api.updateSettings(patch);
    } catch (error) {
      await showStorageError("PreferencesFailure", error, language);
    }
  }

  async function setLaunchAtStartup(enabled: boolean) {
    try {
      await invoke("set_launch_at_startup", { enabled });
    } catch (error) {
      if (typeof error === "object" && error && "startup" in error) {
        await showMessage(
          `${t("StartupRegistrationFailure")}\n${String((error as { startup: string }).startup)}`,
          t("ApplicationTitle"),
          "warning",
        );
      } else {
        await showStorageError("PreferencesFailure", error, language);
      }
    }
  }

  async function checkForUpdates() {
    setChecking(true);
    try {
      await invoke("check_for_updates", { userInitiated: true });
    } finally {
      setChecking(false);
    }
  }

  return (
    <div className="page">
      <div className="page-body">
        <h1 className="page-title">{t("SettingsApplicationTitle")}</h1>
        <p className="page-subtitle page-subtitle-gap">{t("SettingsApplicationSubtitle")}</p>

        <section className="card" style={{ marginTop: 24 }}>
          <h2 className="section-heading">{t("AppearanceHeading")}</h2>
          <div className="row" style={{ marginTop: 14 }}>
            <div className="field" style={{ margin: "0 32px 8px 0" }}>
              <label className="field-label" htmlFor="ui-language">
                {t("InterfaceLanguage")}
              </label>
              <select
                id="ui-language"
                className="select"
                style={{ width: 200 }}
                value={settings.uiLanguage}
                onChange={(event) => void save({ uiLanguage: event.target.value as "fr" | "en" })}
              >
                <option value="fr">{t("French")}</option>
                <option value="en">{t("English")}</option>
              </select>
            </div>
            <div className="field" style={{ marginBottom: 8 }}>
              <span className="field-label">{t("InterfaceTheme")}</span>
              <div className="segmented" role="radiogroup" aria-label={t("InterfaceTheme")}>
                {(["system", "light", "dark"] as const).map((theme, index) => (
                  <button
                    key={theme}
                    role="radio"
                    aria-checked={settings.uiTheme === theme}
                    style={index > 0 ? { marginLeft: 2 } : undefined}
                    onClick={() => void save({ uiTheme: theme })}
                  >
                    {t({ system: "ThemeSystem", light: "ThemeLight", dark: "ThemeDark" }[theme])}
                  </button>
                ))}
              </div>
            </div>
          </div>
          <p className="caption">{t("InterfaceThemeHelp")}</p>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <Toggle checked={settings.launchAtStartup} label={t("LaunchAtStartup")} onChange={(value) => void setLaunchAtStartup(value)} />
          <p className="caption" style={{ marginTop: 8 }}>
            {t("LaunchAtStartupHelp")}
          </p>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("ApplicationUpdatesHeading")}</h2>
          <div className="row" style={{ marginTop: 12 }}>
            <span className="body-text">{t("ApplicationVersionLabel")}</span>
            <span className="body-text" style={{ marginLeft: 6 }}>
              {version}
            </span>
          </div>
          <div style={{ marginTop: 12 }}>
            <button className="btn btn-secondary" disabled={checking} onClick={() => void checkForUpdates()}>
              {t("CheckForUpdates")}
            </button>
          </div>
          {checking && (
            <p className="caption" style={{ marginTop: 8 }}>
              {t("UpdateChecking")}
            </p>
          )}
        </section>
      </div>
    </div>
  );
}
