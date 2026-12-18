import { api, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import type { MainPage, SettingsSection } from "./MainWindow";

export function HomePage({
  snapshot,
  onNavigate,
  onSettings,
}: {
  snapshot: Snapshot;
  onNavigate: (page: MainPage) => void;
  onSettings: (section: SettingsSection) => void;
}) {
  const { t } = useI18n();
  const home = snapshot.home;
  return (
    <div className="page">
      <div className="page-body">
        <h1 className="page-title">{t("HomeTitle")}</h1>
        <p className="page-subtitle page-subtitle-gap">{t("HomeSubtitle")}</p>

        <section className="card home-status-card">
          <div className="accent" />
          <div className="body">
            <h2 className="section-heading">{t("HomeStatusHeading")}</h2>
            <p className="body-text" style={{ marginTop: 10, fontWeight: 600 }}>
              {home.assistantStatus}
            </p>
            <p className="secondary-text" style={{ marginTop: 6 }}>
              {home.activePackageStatus}
            </p>
            <p className="secondary-text" style={{ marginTop: 6 }}>
              {home.nextSeriesStatus}
            </p>
            <p className="secondary-text" style={{ marginTop: 6 }}>
              {home.reviewSummary}
            </p>
            {home.teamsFailureVisible && (
              <p className="secondary-text" style={{ marginTop: 6 }}>
                {t("TeamsDetectionFailure")}
              </p>
            )}
            {home.packageHintVisible && (
              <p className="caption" style={{ marginTop: 10 }}>
                {t("SelectPackageForReview")}
              </p>
            )}
            <div className="row gap-8" style={{ marginTop: 14 }}>
              <button className="btn btn-primary" disabled={!home.startEnabled} onClick={() => void api.startAssistant()}>
                {t("StartAssistant")}
              </button>
              <button className="btn btn-secondary" disabled={!home.pauseEnabled} onClick={() => void api.pauseAssistant()}>
                {t("PauseAssistant")}
              </button>
              <button className="btn btn-secondary" disabled={!home.presentEnabled} onClick={() => void api.presentReview()}>
                {t("PresentReview")}
              </button>
            </div>
            {home.presentUnavailableReason && (
              <p className="caption" style={{ marginTop: 8 }} aria-live="polite">
                {home.presentUnavailableReason}
              </p>
            )}
            <div className="row" style={{ marginTop: 12 }}>
              <button className="btn btn-secondary btn-small" style={{ margin: "0 8px 8px 0" }} onClick={() => onSettings("reviews")}>
                {t("HomeReviewSettings")}
              </button>
              <button className="btn btn-secondary btn-small" style={{ margin: "0 8px 8px 0" }} onClick={() => onSettings("companion")}>
                {t("HomeCompanionSettings")}
              </button>
              <button className="btn btn-secondary btn-small" style={{ margin: "0 8px 8px 0" }} onClick={() => onNavigate("packages")}>
                {t("HomeManagePackages")}
              </button>
            </div>
          </div>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("HomeCompanionHeading")}</h2>
          <button
            className="btn btn-secondary"
            style={{ marginTop: 14 }}
            disabled={!home.companionVisibilityEnabled}
            onClick={() => void api.toggleCompanionVisibility()}
          >
            {home.companionVisibilityLabel}
          </button>
        </section>
      </div>
    </div>
  );
}
