import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { api, type CardRecord, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Glyph } from "../icons";
import { CardContent } from "../components/CardContent";
import { Bubble, useBubbleLayout } from "./Bubble";
import "./overlays.css";

type Outcome = "again" | "hard" | "good" | "easy";

const outcomes: { outcome: Outcome; key: string; className: string }[] = [
  { outcome: "again", key: "ReviewAgain", className: "review-again" },
  { outcome: "hard", key: "ReviewHard", className: "review-hard" },
  { outcome: "good", key: "ReviewGood", className: "review-good" },
  { outcome: "easy", key: "ReviewEasy", className: "review-easy" },
];

/** Surface padding (16 + 18), border (2), content margins (10 + 12), actions margin (10) of `ReviewPromptWindow`. */
const FIXED_VERTICAL_SPACE = 16 + 18 + 2 + 10 + 12 + 10;

export type PromptBubbleProps = {
  card: CardRecord;
  packageName: string | null;
  title: string;
  counter: string | null;
  levelLabels: [string, string, string, string];
  canEdit: boolean;
  onAnswer: (outcome: Outcome) => Promise<void> | void;
  onAnother: () => void;
  onClose: () => void;
  onEdit: () => void;
};

/** Content of `ReviewPromptWindow`, shared by the review prompt and the bubble size preview. */
export function PromptBubble({ card, packageName, title, counter, levelLabels, canEdit, onAnswer, onAnother, onClose, onEdit }: PromptBubbleProps) {
  const { t } = useI18n();
  const layout = useBubbleLayout();
  const [revealed, setRevealed] = useState(false);
  const [busy, setBusy] = useState(false);
  const [scrollMaxHeight, setScrollMaxHeight] = useState(360);
  const [moreBelow, setMoreBelow] = useState(false);
  const header = useRef<HTMLDivElement>(null);
  const actions = useRef<HTMLDivElement>(null);
  const scroller = useRef<HTMLDivElement>(null);

  useEffect(() => {
    setRevealed(false);
    setBusy(false);
    scroller.current?.scrollTo({ top: 0 });
  }, [card.id]);

  // `UpdateQuestionViewportHeight`.
  useLayoutEffect(() => {
    const update = () => {
      const available = 620 - FIXED_VERTICAL_SPACE - (header.current?.offsetHeight ?? 0) - (actions.current?.offsetHeight ?? 0);
      setScrollMaxHeight(Math.max(0, Math.min(360, available)));
    };
    update();
    const observer = new ResizeObserver(update);
    if (header.current) observer.observe(header.current);
    if (actions.current) observer.observe(actions.current);
    return () => observer.disconnect();
  }, []);

  // `UpdateQuestionScrollIndicator`.
  const updateIndicator = useCallback(() => {
    const element = scroller.current;
    if (!element) return;
    const scrollable = element.scrollHeight - element.clientHeight;
    setMoreBelow(scrollable > 0 && element.scrollTop < scrollable - 1);
  }, []);
  useEffect(() => {
    const element = scroller.current;
    if (!element) return;
    const observer = new ResizeObserver(updateIndicator);
    observer.observe(element);
    if (element.firstElementChild) observer.observe(element.firstElementChild);
    updateIndicator();
    return () => observer.disconnect();
  }, [updateIndicator, card.id]);

  async function answer(outcome: Outcome) {
    setBusy(true);
    try {
      await onAnswer(outcome);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Bubble layout={layout} width={500}>
      <div className="bubble-surface prompt-surface" aria-disabled={busy}>
        <div ref={header} className="prompt-header">
          <span className="section-heading prompt-title">{title}</span>
          {counter && <span className="caption prompt-counter">{counter}</span>}
          <button className="btn btn-ghost-icon prompt-close" title={t("CloseBubble")} aria-label={t("CloseBubble")} disabled={busy} onClick={onClose}>
            <Glyph name="close" size={11} />
          </button>
        </div>
        <div className="prompt-content-area">
          <div ref={scroller} className="prompt-scroll" style={{ maxHeight: scrollMaxHeight }} onScroll={updateIndicator}>
            <div>
              <CardContent card={card} showAnswer={revealed} packageName={packageName} />
            </div>
          </div>
          {moreBelow && (
            <div className="prompt-scroll-indicator" aria-label={t("MoreContentBelow")}>
              <svg width="14" height="14" viewBox="0 0 16 16" aria-hidden="true">
                <path d="M2.5 5.5 8 11l5.5-5.5" fill="none" stroke="currentColor" strokeWidth="1.4" />
              </svg>
            </div>
          )}
        </div>
        <div ref={actions} className="prompt-actions">
          <div className="card-divider" style={{ marginBottom: 10 }} />
          <div className="prompt-actions-grid">
            <button className="btn btn-ghost btn-small review-another prompt-another" disabled={busy} onClick={onAnother}>
              {t("AnotherQuestion")}
            </button>
            <div className="prompt-right-actions">
              {!revealed && (
                <button className="btn btn-primary btn-small" disabled={busy} onClick={() => setRevealed(true)}>
                  {t("RevealAnswerButton")}
                </button>
              )}
              {revealed && canEdit && (
                <button className="btn btn-ghost btn-small" style={{ marginTop: 6 }} disabled={busy} onClick={onEdit}>
                  {t("EditCard")}
                </button>
              )}
            </div>
            {revealed && (
              <div className="prompt-review-actions">
                {outcomes.map((item, index) => (
                  <div key={item.outcome} className="prompt-review-action" style={{ marginRight: index < 3 ? 6 : 0 }}>
                    <button className={`btn review-tone ${item.className}`} disabled={busy} onClick={() => void answer(item.outcome)}>
                      {t(item.key)}
                    </button>
                    <span className="caption prompt-level">{levelLabels[index]}</span>
                  </div>
                ))}
              </div>
            )}
          </div>
        </div>
      </div>
    </Bubble>
  );
}

/** Port of `ReviewPromptWindow`. */
export function PromptWindow({ snapshot }: { snapshot: Snapshot }) {
  const { t, f } = useI18n();
  const prompt = snapshot.prompt;

  useEffect(() => {
    document.title = t("ReviewWindowTitle");
  }, [t]);

  if (!prompt) {
    if (!snapshot.bubblePreview) return null;
    // `ReviewPromptWindow.CreatePreview`: looks like a question, records nothing, any answer closes it.
    const close = () => void api.setBubblePreview(false);
    const card: CardRecord = {
      id: "bubble-preview",
      uid: "bubble-preview",
      packageId: "",
      position: 0,
      question: t("BubblePreviewQuestion"),
      answer: t("BubblePreviewAnswer"),
      explanation: t("BubblePreviewExplanation"),
      language: snapshot.language,
      createdAt: new Date().toISOString(),
      tags: [],
      reviewLevel: 0,
      type: "card",
      choices: [],
      imageData: null,
      answerImageData: null,
      deckContent: null,
    };
    const level = (next: number) => f("ReviewLevelChange", 0, next);
    return (
      <PromptBubble
        card={card}
        packageName={null}
        title={t("BubblePreviewTitle")}
        counter={null}
        levelLabels={[level(0), level(0), level(1), level(2)]}
        canEdit={false}
        onAnswer={close}
        onAnother={close}
        onClose={close}
        onEdit={() => {}}
      />
    );
  }
  return (
    <PromptBubble
      key={`${prompt.solicitationId}:${prompt.card.id}:${prompt.eventId ?? ""}`}
      card={prompt.card}
      packageName={prompt.packageName}
      title={t("Question")}
      counter={prompt.counter}
      levelLabels={prompt.levelLabels}
      canEdit={!prompt.card.deckContent}
      onAnswer={(outcome) => api.promptAnswer(prompt.solicitationId, outcome)}
      onAnother={() => void api.promptAnother(prompt.solicitationId)}
      onClose={() => void api.promptHide(prompt.solicitationId)}
      onEdit={() => void api.showMain(`editCard:${prompt.card.packageId}:${prompt.card.id}`)}
    />
  );
}
