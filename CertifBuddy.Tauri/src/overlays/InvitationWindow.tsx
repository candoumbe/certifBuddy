import { useEffect, useState } from "react";
import { api, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Bubble, useBubbleLayout } from "./Bubble";
import "./overlays.css";

/** Port of `ReviewInvitationWindow`. */
export function InvitationWindow({ snapshot }: { snapshot: Snapshot }) {
  const { t } = useI18n();
  const layout = useBubbleLayout();
  const invitation = snapshot.invitation;
  const [clicked, setClicked] = useState<"show" | "snooze" | null>(null);

  useEffect(() => {
    document.title = t("ReviewInvitation");
  }, [t]);

  // v1 creates a new window for each invitation: re-enable the buttons once it is gone.
  useEffect(() => {
    if (!invitation) setClicked(null);
  }, [invitation]);

  const snoozeLabel = invitation?.snoozeLabel ?? "";
  return (
    <Bubble layout={{ ...layout, zoom: 1 }} width={452}>
      <div className="bubble-surface invitation-surface">
        <span className="invitation-accent" />
        <div className="invitation-content">
          <p className="section-heading invitation-text">{t("ReviewInvitation")}</p>
          <div className="invitation-actions">
            <button
              className="btn btn-primary btn-small invitation-button"
              disabled={clicked !== null}
              onClick={() => {
                setClicked("show");
                void api.invitationStart();
              }}
            >
              {t("ShowReviewInvitation")}
            </button>
            <button
              className="btn btn-secondary btn-small invitation-button invitation-snooze"
              aria-label={snoozeLabel}
              disabled={clicked !== null}
              onClick={() => {
                setClicked("snooze");
                void api.invitationSnooze();
              }}
            >
              {snoozeLabel}
            </button>
          </div>
        </div>
      </div>
    </Bubble>
  );
}
