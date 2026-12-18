import { Component, Fragment, useState, type ErrorInfo, type ReactNode } from "react";
import { openUrl } from "@tauri-apps/plugin-opener";
import type { CardRecord, DeckCard, DeckElement } from "../api";
import { showMessage } from "../api";
import { useI18n } from "../i18n";
import { Glyph } from "../icons";
import { Modal } from "./Modal";
import { MarkdownError, hasVisibleText, parseMarkdown } from "./deckMarkdown";
import "./cardContent.css";

const LINK_PATTERN = /(?:https?:\/\/|www\.)[^\s<>]+/gi;

function countDelimiters(value: string, opening: string, closing: string) {
  return { opening: [...value].filter((c) => c === opening).length, closing: [...value].filter((c) => c === closing).length };
}

/** `LinkifiedTextBlock.TrimTrailingPunctuation`. */
function trimTrailingPunctuation(value: string): string {
  let end = value.length;
  while (end > 0 && ".,;:!?".includes(value[end - 1])) end--;
  const link = value.slice(0, end);
  const parentheses = countDelimiters(link, "(", ")");
  const brackets = countDelimiters(link, "[", "]");
  const braces = countDelimiters(link, "{", "}");
  while (end > 0) {
    const character = value[end - 1];
    if (character === ")" && parentheses.closing > parentheses.opening) parentheses.closing--;
    else if (character === "]" && brackets.closing > brackets.opening) brackets.closing--;
    else if (character === "}" && braces.closing > braces.opening) braces.closing--;
    else return value.slice(0, end);
    end--;
  }
  return "";
}

/** Renders text with clickable web links, like `LinkifiedTextBlock.AppendLinks`. */
export function Linkified({ text }: { text: string }) {
  const { t, f } = useI18n();
  const parts: ReactNode[] = [];
  let cursor = 0;
  for (const match of text.matchAll(LINK_PATTERN)) {
    const linkText = trimTrailingPunctuation(match[0]);
    if (!linkText) continue;
    const start = match.index ?? 0;
    if (start > cursor) parts.push(text.slice(cursor, start));
    const uri = /^www\./i.test(linkText) ? `https://${linkText}` : linkText;
    let valid = false;
    try {
      valid = ["http:", "https:"].includes(new URL(uri).protocol);
    } catch {
      valid = false;
    }
    parts.push(
      valid ? (
        <a
          key={start}
          href={uri}
          onClick={(event) => {
            event.preventDefault();
            void openUrl(uri).catch((error) =>
              showMessage(f("ExternalLinkOpenFailedMessage", String(error)), t("ExternalLinkOpenFailedTitle"), "error"),
            );
          }}
        >
          {linkText}
        </a>
      ) : (
        linkText
      ),
    );
    cursor = start + linkText.length;
  }
  if (cursor < text.length) parts.push(text.slice(cursor));
  return <>{parts}</>;
}

function imageUrl(base64: string): string {
  const mime = base64.startsWith("iVBORw0KGgo") ? "image/png" : "image/jpeg";
  return `data:${mime};base64,${base64}`;
}

function ZoomableImage({ data, alt, maxWidth }: { data: string; alt: string; maxWidth?: number }) {
  const { t } = useI18n();
  const [failed, setFailed] = useState(false);
  const [open, setOpen] = useState(false);
  if (failed) return null;
  return (
    <div className="card-image-container">
      <img src={imageUrl(data)} alt={alt} style={{ maxHeight: 200, maxWidth }} onError={() => setFailed(true)} />
      <button className="btn btn-secondary btn-icon card-image-zoom" title={t("OpenImageLarger")} aria-label={t("OpenImageLarger")} onClick={() => setOpen(true)}>
        <Glyph name="zoom" size={15} />
      </button>
      {open && (
        <Modal title={t("OpenImageLarger")} width={1100} height={820} onClose={() => setOpen(false)}>
          <div className="image-preview">
            <img src={imageUrl(data)} alt={alt} />
          </div>
        </Modal>
      )}
    </div>
  );
}

// ---------- Legacy cards ----------

type ChoiceOutcome = "correctSelected" | "incorrectSelected" | "correctMissed" | null;

function LegacyCard({ card, showAnswer, packageName }: { card: CardRecord; showAnswer: boolean; packageName: string | null }) {
  const { t, f } = useI18n();
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const isQcm = card.type === "qcm";
  const isMultiple = card.choices.filter((choice) => choice.isCorrect).length > 1;
  const derived = card.choices.filter((choice) => choice.isCorrect).map((choice) => choice.text).join("\n");
  const hasCustomAnswer = !isQcm || card.answer.trim() !== derived;
  const hasAnswerImage = card.answerImageData !== null;
  const hasExplanation = !!card.explanation?.trim();
  const answerVisible = showAnswer && (!isQcm || hasCustomAnswer || hasAnswerImage || hasExplanation);

  function toggle(text: string) {
    if (showAnswer) return;
    setSelected((current) => {
      const next = new Set(isMultiple ? current : []);
      if (isMultiple && current.has(text)) next.delete(text);
      else next.add(text);
      return next;
    });
  }

  function outcome(text: string, isCorrect: boolean): ChoiceOutcome {
    const isSelected = selected.has(text);
    if (isCorrect && isSelected) return "correctSelected";
    if (!isCorrect && isSelected) return "incorrectSelected";
    if (isCorrect) return "correctMissed";
    return null;
  }

  const statusKey = { correctSelected: "QcmCorrectSelected", incorrectSelected: "QcmIncorrectSelected", correctMissed: "QcmCorrectMissed" };
  const statusClass = { correctSelected: "status-good", incorrectSelected: "status-error", correctMissed: "status-hard" };

  return (
    <div className="card-content">
      {card.question.trim() && (
        <p className="card-question selectable">
          {card.question}
        </p>
      )}
      {card.imageData && <ZoomableImage data={card.imageData} alt={card.question} />}
      {packageName && <p className="caption" style={{ marginTop: 8 }}>{f("ReviewPackageOrigin", packageName)}</p>}
      {isQcm && (
        <div style={{ marginTop: 12 }}>
          <p className="caption" style={{ marginBottom: 6, fontWeight: 700 }}>
            {t(isMultiple ? "QcmMultipleAnswersHint" : "QcmSingleAnswerHint")}
          </p>
          {card.choices.map((choice) => {
            const result = showAnswer ? outcome(choice.text, choice.isCorrect) : null;
            const className = `qcm-choice ${showAnswer ? "revealed" : ""} ${result ? result.replace(/[A-Z]/g, (c) => `-${c.toLowerCase()}`) : ""}`;
            return (
              <div key={choice.text} className={className}>
                <label className={isMultiple ? "checkbox card-choice" : "radio card-choice"}>
                  <input
                    type={isMultiple ? "checkbox" : "radio"}
                    name={`qcm-${card.id}`}
                    checked={selected.has(choice.text)}
                    tabIndex={showAnswer ? -1 : undefined}
                    onChange={() => toggle(choice.text)}
                  />
                  <span>{choice.text}</span>
                </label>
                {result && (
                  <p className={`choice-status ${statusClass[result]}`} style={{ marginLeft: isMultiple ? 28 : 24 }}>
                    {t(statusKey[result])}
                  </p>
                )}
              </div>
            );
          })}
          {showAnswer && <p className="caption" style={{ marginTop: 2 }}>{t("QcmSelfAssessmentHint")}</p>}
        </div>
      )}
      {answerVisible && (
        <div className="review-answer-surface">
          {(!isQcm || hasCustomAnswer || hasAnswerImage) && (
            <p className="caption" style={{ fontWeight: 700 }}>
              {t("Answer")}
            </p>
          )}
          {(!isQcm || hasCustomAnswer) && <p className="card-answer selectable">{card.answer}</p>}
          {card.answerImageData && <ZoomableImage data={card.answerImageData} alt={t("Answer")} maxWidth={340} />}
          {hasExplanation && (
            <p className="card-explanation selectable" style={{ marginTop: !isQcm || hasCustomAnswer || hasAnswerImage ? 8 : 0 }}>
              <Linkified text={card.explanation!} />
            </p>
          )}
        </div>
      )}
    </div>
  );
}

// ---------- Deck v2 cards ----------

type DeckValues = Record<string, string | boolean>;

/**
 * Renders one line of a deck section. A plain function called during the parent's render, not a
 * component: it records the elements it places in `used`, which the parent reads right after to
 * skip them in its own list. As a child component it would run after that read (and twice under
 * StrictMode, reporting every reference as a duplicate).
 */
function renderDeckInline(
  text: string,
  elements: DeckElement[],
  used: Set<string>,
  render: (element: DeckElement, inline: boolean) => ReactNode,
): ReactNode {
  const tokens = parseMarkdown(text);
  const output: ReactNode[] = [];
  for (let index = 0; index < tokens.length; index++) {
    let token = tokens[index];
    if (token.kind === "text") {
      let end = index + 1;
      while (end < tokens.length && tokens[end].kind === "text" && tokens[end].bold === token.bold && tokens[end].italic === token.italic) end++;
      token = { ...token, value: tokens.slice(index, end).map((part) => part.value).join("") };
      index = end - 1;
    }
    if (token.kind === "reference") {
      const element = elements.find((candidate) => candidate.Id === token.value);
      if (!element || used.has(element.Id)) throw new MarkdownError(`L’élément « ${token.value} » apparaît plusieurs fois.`);
      used.add(element.Id);
      output.push(<Fragment key={index}>{render(element, true)}</Fragment>);
      continue;
    }
    let node: ReactNode = token.kind === "text" ? <Linkified text={token.value} /> : token.kind === "code" ? <code>{token.value}</code> : token.value;
    if (token.italic) node = <em>{node}</em>;
    if (token.bold) node = <strong>{node}</strong>;
    output.push(<Fragment key={index}>{node}</Fragment>);
  }
  return <>{output}</>;
}

function DeckSection({ text, section, elements, render, instructions }: {
  text: string | null;
  section: 0 | 1;
  elements: DeckElement[];
  render: (element: DeckElement, inline: boolean) => ReactNode;
  instructions?: boolean;
}) {
  const used = new Set<string>();
  const blocks: ReactNode[] = [];
  if (text) {
    const lines = text.replace(/\r\n/g, "\n").replace(/\r/g, "\n").split("\n");
    lines.forEach((line, index) => {
      if (line.length === 0) {
        if (index < lines.length - 1) blocks.push(<div key={`s${index}`} className="deck-paragraph-spacing" />);
        return;
      }
      blocks.push(
        <p key={`l${index}`} className={instructions ? "deck-line deck-instructions-line" : "deck-line"}>
          {renderDeckInline(line, elements, used, render)}
        </p>,
      );
    });
  }
  let separate = hasVisibleText(text) || used.size > 0;
  let previous: DeckElement | null = null;
  for (const element of elements.filter((candidate) => candidate.Section === section)) {
    if (used.has(element.Id)) continue;
    used.add(element.Id);
    const consecutiveCheckboxes = previous?.$kind === "checkbox" && element.$kind === "checkbox";
    if (separate && !consecutiveCheckboxes && blocks.length > 0) blocks.push(<div key={`g${element.Id}`} className="deck-paragraph-spacing" />);
    blocks.push(
      <div key={element.Id} className="deck-line">
        {render(element, false)}
      </div>,
    );
    separate = true;
    previous = element;
  }
  return <>{blocks}</>;
}

function DeckCardView({ card, deck, showAnswer, packageName }: { card: CardRecord; deck: DeckCard; showAnswer: boolean; packageName: string | null }) {
  const { t, f } = useI18n();
  const [values, setValues] = useState<DeckValues>({});

  function status(text: string, tone: "good" | "hard" | "error") {
    return <p className={`choice-status status-${tone}`}>{text}</p>;
  }

  function render(element: DeckElement): ReactNode {
    if (element.$kind === "image") {
      return <ZoomableImage data={element.ImageData} alt={element.Alt ?? ""} maxWidth={340} />;
    }
    if (element.$kind === "checkbox") {
      const selected = values[element.Id] === true;
      let feedback: ReactNode = null;
      let tone = "";
      if (showAnswer) {
        if (element.Expected === true && selected) {
          feedback = status(t("DeckCorrectAnswer"), "good");
          tone = "correct-selected";
        } else if (element.Expected === true) {
          feedback = status(t("DeckCorrectAnswerMissed"), "hard");
          tone = "correct-missed";
        } else if (element.Expected === false && selected) {
          feedback = status(t("DeckIncorrectAnswer"), "error");
          tone = "incorrect-selected";
        }
      }
      return (
        <span className={`qcm-choice deck-control ${tone}`}>
          <label className="checkbox card-choice">
            <input
              type="checkbox"
              checked={selected}
              aria-label={element.Label}
              tabIndex={showAnswer ? -1 : undefined}
              onChange={(event) => !showAnswer && setValues({ ...values, [element.Id]: event.target.checked })}
            />
            <span>{element.Label}</span>
          </label>
          {feedback}
        </span>
      );
    }
    const value = typeof values[element.Id] === "string" ? (values[element.Id] as string) : "";
    const label = element.Label?.trim() ? (
      <span className="caption deck-choice-label">{element.Label}</span>
    ) : null;
    if (element.Kind === 3) {
      const expected = element.Options.find((option) => option.Id === element.Expected);
      let feedback: ReactNode = null;
      if (showAnswer && expected) {
        if (value === expected.Id) feedback = status(t("DeckCorrectAnswer"), "good");
        else if (!value) feedback = status(`${t("DeckCorrectAnswerMissed")} : ${expected.Label}`, "hard");
        else feedback = status(`${t("DeckIncorrectAnswer")}. ${t("DeckCorrectAnswer")} : ${expected.Label}`, "error");
      }
      return (
        <span className="deck-control deck-select">
          {label}
          <select
            className="select deck-select-input"
            aria-label={element.Label ?? element.Id}
            title={t("DeckSelectPlaceholder")}
            value={value}
            disabled={showAnswer}
            onChange={(event) => setValues({ ...values, [element.Id]: event.target.value })}
          >
            <option value="" disabled hidden>
              {t("DeckSelectPlaceholder")}
            </option>
            {element.Options.map((option) => (
              <option key={option.Id} value={option.Id}>
                {option.Label}
              </option>
            ))}
          </select>
          {feedback}
        </span>
      );
    }
    return (
      <span className="deck-control deck-radio">
        {label}
        <span className={element.Layout === 1 ? "deck-options inline" : "deck-options"}>
          {element.Options.map((option) => {
            let tone = "";
            let feedback: ReactNode = null;
            if (showAnswer && element.Expected !== null) {
              if (option.Id === element.Expected && value === option.Id) {
                tone = "correct-selected";
                feedback = status(t("DeckCorrectAnswer"), "good");
              } else if (option.Id === element.Expected) {
                tone = "correct-missed";
                feedback = status(t("DeckCorrectAnswerMissed"), "hard");
              } else if (value === option.Id) {
                tone = "incorrect-selected";
                feedback = status(t("DeckIncorrectAnswer"), "error");
              }
            }
            return (
              <span key={option.Id} className={`qcm-choice ${showAnswer && element.Expected !== null ? "revealed" : ""} ${tone}`}>
                <label className="radio card-choice">
                  <input
                    type="radio"
                    name={`deck-${card.id}-${element.Id}`}
                    checked={value === option.Id}
                    tabIndex={showAnswer ? -1 : undefined}
                    onChange={() => !showAnswer && setValues({ ...values, [element.Id]: option.Id })}
                  />
                  <span>{option.Label}</span>
                </label>
                {feedback}
              </span>
            );
          })}
        </span>
      </span>
    );
  }

  const controls = deck.Elements.filter((element) => element.$kind !== "image");
  const explicitAnswer = hasVisibleText(deck.Answer) || deck.Elements.some((element) => element.$kind === "image" && element.Section === 1);
  return (
    <div className="card-content deck-card">
      {deck.Instructions?.trim() && (
        <div className="deck-instructions">
          <DeckSection text={deck.Instructions} section={0} elements={[]} render={render} instructions />
        </div>
      )}
      <div className="deck-question">
        <DeckSection text={deck.Question} section={0} elements={deck.Elements} render={render} />
      </div>
      {packageName && <p className="caption" style={{ marginTop: 8 }}>{f("ReviewPackageOrigin", packageName)}</p>}
      {showAnswer && (
        <div className="review-answer-surface">
          <p className="caption" style={{ fontWeight: 700 }}>
            {t("Answer")}
          </p>
          <div className="deck-answer">
            {explicitAnswer ? (
              <DeckSection text={deck.Answer} section={1} elements={deck.Elements} render={render} />
            ) : (
              <>
                <p className="caption" style={{ fontWeight: 700, marginBottom: 6 }}>
                  {t("DeckGeneratedAnswer")}
                </p>
                {controls.map((element) => (
                  <p key={element.Id} className="body-text" style={{ margin: "2px 0" }}>
                    {element.$kind === "checkbox"
                      ? `${element.Label}: ${t(element.Expected === true ? "DeckCheckboxChecked" : "DeckCheckboxUnchecked")}`
                      : element.$kind === "choice"
                        ? `${element.Label ?? element.Id}: ${element.Options.find((option) => option.Id === element.Expected)?.Label ?? ""}`
                        : ""}
                  </p>
                ))}
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

class CardErrorBoundary extends Component<{ fallback: string; children: ReactNode }, { error: string | null }> {
  state = { error: null as string | null };

  static getDerivedStateFromError(error: unknown) {
    return { error: error instanceof MarkdownError ? error.message : String(error) };
  }

  componentDidCatch(_error: unknown, _info: ErrorInfo) {}

  render() {
    return this.state.error ? <p className="validation-text">{this.props.fallback}</p> : this.props.children;
  }
}

/** Port of `CardContentView`: legacy cards, QCM and composed deck v2 cards. */
export function CardContent({ card, showAnswer, packageName = null }: { card: CardRecord; showAnswer: boolean; packageName?: string | null }) {
  const { t } = useI18n();
  return (
    <CardErrorBoundary key={card.id} fallback={t("DeckImageCouldNotBeLoaded")}>
      {card.deckContent ? (
        <DeckCardView card={card} deck={card.deckContent} showAnswer={showAnswer} packageName={packageName} />
      ) : (
        <LegacyCard card={card} showAnswer={showAnswer} packageName={packageName} />
      )}
    </CardErrorBoundary>
  );
}
