import React, { lazy, Suspense } from "react";
import ReactDOM from "react-dom/client";
import { I18nContext } from "./i18n";
import { useSnapshot, useSnapshotI18n, useTheme } from "./hooks";
import "./styles/magellan.css";

const windowKind = new URLSearchParams(window.location.search).get("window") ?? "main";
document.documentElement.dataset.window = windowKind;

const MainWindow = lazy(() => import("./main/MainWindow").then((module) => ({ default: module.MainWindow })));
const CompanionWindow = lazy(() => import("./overlays/CompanionWindow").then((module) => ({ default: module.CompanionWindow })));
const InvitationWindow = lazy(() => import("./overlays/InvitationWindow").then((module) => ({ default: module.InvitationWindow })));
const PromptWindow = lazy(() => import("./overlays/PromptWindow").then((module) => ({ default: module.PromptWindow })));

function Root() {
  const snapshot = useSnapshot();
  const i18n = useSnapshotI18n(snapshot);
  useTheme(snapshot?.theme);
  if (!snapshot) return null;
  return (
    <I18nContext.Provider value={i18n}>
      <Suspense fallback={null}>
        {windowKind === "companion" ? (
          <CompanionWindow snapshot={snapshot} />
        ) : windowKind === "invitation" ? (
          <InvitationWindow snapshot={snapshot} />
        ) : windowKind === "prompt" ? (
          <PromptWindow snapshot={snapshot} />
        ) : (
          <MainWindow snapshot={snapshot} />
        )}
      </Suspense>
    </I18nContext.Provider>
  );
}

ReactDOM.createRoot(document.getElementById("root") as HTMLElement).render(
  <React.StrictMode>
    <Root />
  </React.StrictMode>,
);
