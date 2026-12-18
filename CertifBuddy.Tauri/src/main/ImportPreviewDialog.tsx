import { useRef, useState } from "react";
import { showStorageError } from "../api";
import { useI18n, type I18n } from "../i18n";
import { Modal } from "../components/Modal";
import { Linkified } from "../components/CardContent";
import { transferApi, transferErrorCode, transferErrorMessage, type ImportedCardView, type ImportedPackageView } from "../transferApi";
import "./transfers.css";

type ReviewedCard = { card: ImportedCardView; question: string; answer: string; isExcluded: boolean };

function isBlank(value: string): boolean {
  return value.trim() === "";
}

/** `ReviewedImportCard` diagnostics and status, as in v1 `PackageImportReview`. */
function questionDiagnostic(reviewed: ReviewedCard, index: number, t: I18n["t"]): string {
  return isBlank(reviewed.question) && !reviewed.card.hasImage ? `$.cards[${index}].question: ${t("QuestionRequired")}` : "";
}

function answerDiagnostic(reviewed: ReviewedCard, index: number, t: I18n["t"]): string {
  return isBlank(reviewed.answer) && !reviewed.card.isQcm ? `$.cards[${index}].answer: ${t("AnswerRequired")}` : "";
}

function isValid(reviewed: ReviewedCard, index: number, t: I18n["t"]): boolean {
  return !questionDiagnostic(reviewed, index, t) && !answerDiagnostic(reviewed, index, t);
}

function isCorrected(reviewed: ReviewedCard, index: number, t: I18n["t"]): boolean {
  return isValid(reviewed, index, t) && (reviewed.question !== reviewed.card.question || reviewed.answer !== reviewed.card.answer);
}

function status(reviewed: ReviewedCard, index: number, t: I18n["t"]): string {
  if (reviewed.isExcluded) return t("CardExcluded");
  if (!isValid(reviewed, index, t)) return t("CardInvalid");
  return t(isCorrected(reviewed, index, t) ? "CardCorrected" : "CardValid");
}

/** Port of `ImportPreviewWindow`: reviews, corrects or excludes cards before creating the package. */
export function ImportPreviewDialog({
  token,
  view,
  onClose,
}: {
  token: string;
  view: ImportedPackageView;
  onClose: (packageId: string | null) => void;
}) {
  const i18n = useI18n();
  const { t, f, language } = i18n;
  const [name, setName] = useState(view.title);
  const [nameError, setNameError] = useState("");
  const nameInput = useRef<HTMLInputElement>(null);
  const [cards, setCards] = useState<ReviewedCard[]>(() =>
    view.cards.map((card) => ({ card, question: card.question, answer: card.answer, isExcluded: false })),
  );

  const valid = cards.filter((card, index) => !card.isExcluded && isValid(card, index, t) && !isCorrected(card, index, t)).length;
  const corrected = cards.filter((card, index) => !card.isExcluded && isCorrected(card, index, t)).length;
  const excluded = cards.filter((card) => card.isExcluded).length;
  const invalid = cards.filter((card, index) => !card.isExcluded && !isValid(card, index, t)).length;
  const accepted = valid + corrected;
  const canConfirm = accepted > 0 && invalid === 0;
  const plural = (count: number) => (language === "en" || count === 1 ? "" : "s");
  const summary = f(
    "ImportSummary",
    ...[accepted, valid, corrected, excluded, invalid, cards.length].flatMap((count) => [count, plural(count)]),
  );

  function update(index: number, change: Partial<ReviewedCard>) {
    setCards((current) => current.map((card, position) => (position === index ? { ...card, ...change } : card)));
  }

  async function createPackage() {
    if (!canConfirm) return;
    try {
      const packageId = await transferApi.confirmImportReview(
        token,
        name,
        cards.map(({ question, answer, isExcluded }) => ({ question, answer, isExcluded })),
        language,
      );
      onClose(packageId);
    } catch (error) {
      const code = transferErrorCode(error);
      if (code === "packageNameInvalid" || code === "importFailed") {
        setNameError(code === "packageNameInvalid" ? t("PackageNameValidation") : transferErrorMessage(error));
        nameInput.current?.focus();
      } else {
        await showStorageError("PackageSaveFailed", error, language);
      }
    }
  }

  return (
    <Modal title={t("PreviewTitle")} width={820} height={720} onClose={() => onClose(null)}>
      <form
        className="transfer-window import-preview-window"
        onSubmit={(event) => {
          event.preventDefault();
          void createPackage();
        }}
      >
        <div>
          <label className="field-label semibold" htmlFor="import-package-name">
            {t("PackageName")}
          </label>
          <input
            id="import-package-name"
            ref={nameInput}
            className="input"
            style={{ marginTop: 8 }}
            maxLength={100}
            aria-label={t("PackageName")}
            value={name}
            onChange={(event) => setName(event.target.value)}
            data-autofocus
          />
          <p className="validation-text" style={{ marginTop: 4 }} aria-live="assertive">
            {nameError}
          </p>
        </div>
        <div style={{ margin: "14px 0 10px" }}>
          <p className="secondary-text">{f(view.cards.length === 1 ? "CardCountInSourceSingular" : "CardCountInSourcePlural", view.cards.length)}</p>
          <p className="body-text semibold" style={{ marginTop: 5 }} aria-live="polite">
            {summary}
          </p>
        </div>
        <div className="transfer-list" role="list" aria-label={t("PreviewCards")}>
          {cards.map((reviewed, index) => (
            <div key={index} role="listitem" className="card-list-item">
              <p className="body-text semibold">{f("CardLabel", index + 1)}</p>
              <p className="secondary-text" style={{ marginTop: 3 }}>
                {status(reviewed, index, t)}
              </p>
              <p className="body-text semibold" style={{ margin: "8px 0 3px" }}>
                {t("Question")}
              </p>
              <textarea
                className="input transfer-textarea"
                aria-label={t("QuestionCard")}
                value={reviewed.question}
                onChange={(event) => update(index, { question: event.target.value })}
              />
              <p className="validation-text" style={{ marginTop: 3 }}>
                {questionDiagnostic(reviewed, index, t)}
              </p>
              {reviewed.card.hasImage && (
                <p className="caption" style={{ marginTop: 5 }}>
                  {t("CardImageAttached")}
                </p>
              )}
              {reviewed.card.hasAnswerImage && (
                <p className="caption" style={{ marginTop: 5 }}>
                  {t("AnswerImageAttached")}
                </p>
              )}
              <p className="body-text semibold" style={{ margin: "8px 0 3px" }}>
                {t("Answer")}
              </p>
              <textarea
                className="input transfer-textarea"
                aria-label={t("AnswerCard")}
                value={reviewed.answer}
                onChange={(event) => update(index, { answer: event.target.value })}
              />
              <p className="validation-text" style={{ marginTop: 3 }}>
                {answerDiagnostic(reviewed, index, t)}
              </p>
              <CardDetails card={reviewed.card} />
              <label className="checkbox" style={{ marginTop: 10 }}>
                <input
                  type="checkbox"
                  checked={reviewed.isExcluded}
                  aria-label={t("ExcludeCard")}
                  onChange={(event) => update(index, { isExcluded: event.target.checked })}
                />
                {t("ExcludeCard")}
              </label>
            </div>
          ))}
        </div>
        <div className="dialog-actions transfer-actions" style={{ marginTop: 16 }}>
          <button type="button" className="btn btn-secondary" style={{ width: 100 }} onClick={() => onClose(null)}>
            {t("Cancel")}
          </button>
          <button type="submit" className="btn btn-primary" style={{ width: 170 }} disabled={!canConfirm}>
            {t("CreatePackage")}
          </button>
        </div>
      </form>
    </Modal>
  );
}

/** The QCM, explanation, language and tags lines shared with `LibraryCardsWindow`. */
export function CardDetails({ card, showQcm = true }: { card: ImportedCardView; showQcm?: boolean }) {
  const { t } = useI18n();
  return (
    <>
      {showQcm && card.isQcm && (
        <p className="body-text pre-wrap" style={{ marginTop: 6 }}>
          <span className="semibold">{t("QcmTypePrefix")}</span>
          {"\n"}
          {card.choicesDisplay}
        </p>
      )}
      <p className="secondary-text pre-wrap" style={{ marginTop: 6 }}>
        {t("ExplanationPrefix")}
        <Linkified text={card.explanation ?? ""} />
      </p>
      <p className="caption pre-wrap" style={{ marginTop: 4 }}>
        {`${t("LanguagePrefix")} ${card.language ?? ""} ${t("TagsPrefix")} ${card.tagsDisplay}`}
      </p>
    </>
  );
}
