import { useEffect, useState, type ReactNode } from "react";
import { listen } from "@tauri-apps/api/event";
import { openUrl } from "@tauri-apps/plugin-opener";
import type { CardRecord, Snapshot } from "../api";
import { api, showMessage, showStorageError } from "../api";
import { CardEditor, type EditedCard } from "../components/CardEditor";
import { AccessText, accessKey, plain, useI18n } from "../i18n";
import { useAltPressed } from "../hooks";
import { Glyph, MagellanIcon, type MagellanIconName } from "../icons";
import appIcon from "../assets/app.ico";
import { HomePage } from "./HomePage";
import { ApplicationSettingsPage } from "./ApplicationSettingsPage";
import { ReviewSettingsPage } from "./ReviewSettingsPage";
import { CompanionSettingsPage } from "./CompanionSettingsPage";
import { PackagesPage } from "./PackagesPage";
import { StatisticsPage } from "./StatisticsPage";
import { TransferHost } from "./TransferHost";
import "./main.css";

export type MainPage = "home" | "packages" | "statistics" | "settings";
export type SettingsSection = "application" | "reviews" | "companion";

const otherResourcesUrl =
  "https://dev.azure.com/exakis-lyn-log-net/Exakis%20-%20Collectif%20Industrialisation%20et%20Amelioration/_wiki/wikis/Exakis%20-%20CIA%20Wiki/53/Certifications";

type NavItem = { page: MainPage | "otherResources"; key: string; icon: MagellanIconName };

const navigation: NavItem[] = [
  { page: "home", key: "NavigationHome", icon: "home" },
  { page: "packages", key: "NavigationPackages", icon: "layers" },
  { page: "statistics", key: "NavigationStatistics", icon: "chart" },
  { page: "otherResources", key: "NavigationOtherResources", icon: "book" },
  { page: "settings", key: "NavigationSettings", icon: "settings" },
];

export function MainWindow({ snapshot }: { snapshot: Snapshot }) {
  const { t, f, language } = useI18n();
  const alt = useAltPressed();
  const [page, setPage] = useState<MainPage>("home");
  const [section, setSection] = useState<SettingsSection>("application");

  function navigateToSettings(next: SettingsSection) {
    setSection(next);
    setPage("settings");
  }

  async function openOtherResources() {
    try {
      await openUrl(otherResourcesUrl);
    } catch (error) {
      await showMessage(f("OtherResourcesOpenFailedMessage", String(error)), t("OtherResourcesOpenFailedTitle"), "error");
    }
  }

  function activate(item: NavItem) {
    if (item.page === "otherResources") void openOtherResources();
    else if (item.page === "settings") navigateToSettings("application");
    else setPage(item.page);
  }

  const [editing, setEditing] = useState<CardRecord | null>(null);

  useEffect(() => {
    const unlisten = listen<string>("navigate", (event) => {
      if (event.payload === "companion" || event.payload === "reviews" || event.payload === "application") {
        navigateToSettings(event.payload);
      } else if (event.payload.startsWith("editCard:")) {
        const [, packageId, cardId] = event.payload.split(":");
        void api.packageCards(packageId).then(
          (cards) => setEditing(cards.find((card) => card.id === cardId) ?? null),
          (error: unknown) => void showStorageError("PackageCardsNotLoaded", error, language),
        );
      }
    });
    return () => void unlisten.then((stop) => stop());
  }, [language]);

  /** `ReviewPromptWindow.EditCard_Click`: the editor opens over the main window. */
  async function saveEditedCard(card: CardRecord, edited: EditedCard) {
    setEditing(null);
    try {
      if (!(await api.updateCard(card.id, edited.content, edited.reviewLevel, true))) {
        await showMessage(t("CardEditStale"), t("CardEditorInvalidTitle"), "warning");
        await api.promptCloseStale(card.id);
      }
    } catch (error) {
      await showStorageError("CardNotSaved", error, language);
    }
  }

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => {
      if (!event.altKey || event.ctrlKey || event.metaKey) return;
      const item = navigation.find((candidate) => accessKey(t(candidate.key)) === event.key.toLowerCase());
      if (item) {
        event.preventDefault();
        activate(item);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  });

  useEffect(() => {
    document.title = t("ApplicationTitle");
  }, [language, t]);

  let content: ReactNode;
  if (page === "home") {
    content = <HomePage snapshot={snapshot} onNavigate={setPage} onSettings={navigateToSettings} />;
  } else if (page === "packages") {
    content = <PackagesPage snapshot={snapshot} />;
  } else if (page === "statistics") {
    content = <StatisticsPage snapshot={snapshot} />;
  } else {
    content = (
      <div className="settings-page">
        <div className="settings-section-navigation" role="tablist" aria-label={t("SettingsNavigationHeading")}>
          {(["application", "reviews", "companion"] as const).map((value) => {
            const key = { application: "SettingsApplicationTab", reviews: "SettingsReviewsTab", companion: "SettingsCompanionTab" }[value];
            return (
              <button
                key={value}
                role="tab"
                className="settings-tab"
                aria-selected={section === value}
                onClick={() => setSection(value)}
              >
                <AccessText label={t(key)} showKeys={alt} />
              </button>
            );
          })}
        </div>
        <div className="settings-surface">
          {section === "application" && <ApplicationSettingsPage snapshot={snapshot} />}
          {section === "reviews" && <ReviewSettingsPage snapshot={snapshot} />}
          {section === "companion" && <CompanionSettingsPage snapshot={snapshot} />}
        </div>
      </div>
    );
  }

  return (
    <div className="main-window">
      <nav className="side-nav" aria-label={t("NavigationHeading")}>
        <div className="side-nav-brand">
          <div className="side-nav-brand-row">
            <span className="side-nav-logo">
              <img src={appIcon} width={26} height={26} alt={t("ApplicationTitle")} />
            </span>
            <span className="side-nav-title">{t("ApplicationTitle")}</span>
          </div>
          <div className="side-nav-beam" />
        </div>
        <div className="side-nav-items">
          {navigation.map((item) => {
            const label = t(item.key);
            const isActive = item.page === page;
            const external = item.page === "otherResources";
            return (
              <button
                key={item.key}
                className={isActive ? "nav-item active" : "nav-item"}
                aria-current={isActive ? "page" : undefined}
                aria-keyshortcuts={`Alt+${accessKey(label)?.toUpperCase()}`}
                aria-label={external ? t("OtherResourcesAccessibleName") : plain(label)}
                title={external ? t("OtherResourcesRedirectHint") : undefined}
                onClick={() => activate(item)}
              >
                <MagellanIcon name={item.icon} />
                <AccessText label={label} showKeys={alt} />
                {external && <Glyph name="externalLink" size={12} className="nav-external" />}
              </button>
            );
          })}
        </div>
      </nav>
      <main className="main-content">{content}</main>
      {editing && <CardEditor card={editing} onCancel={() => setEditing(null)} onSave={(edited) => void saveEditedCard(editing, edited)} />}
      <TransferHost />
    </div>
  );
}
