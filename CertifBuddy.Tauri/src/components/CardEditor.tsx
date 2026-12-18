import { useState } from "react";
import { invoke } from "@tauri-apps/api/core";
import { open } from "@tauri-apps/plugin-dialog";
import type { CardChoice, CardContentInput, CardRecord } from "../api";
import { useI18n } from "../i18n";
import { Modal } from "./Modal";

/** `CardChoices.FormatEditorText`. */
function formatChoices(choices: CardChoice[]): string {
  return choices.map((choice) => `${choice.isCorrect ? "[x]" : "[ ]"} ${choice.text}`).join("\n");
}

/** `CardChoices.ParseEditorText`. */
function parseChoices(value: string): CardChoice[] {
  return value
    .split(/[\r\n]/)
    .map((line) => line.trim())
    .filter((line) => line.length > 0)
    .map((line) => {
      if (line.slice(0, 3).toLowerCase() === "[x]") return { text: line.slice(3).trim(), isCorrect: true };
      if (line.startsWith("[ ]") || line.startsWith("[]")) return { text: line.slice(line.indexOf("]") + 1).trim(), isCorrect: false };
      return { text: line, isCorrect: false };
    });
}

function derivedAnswer(card: CardRecord): string {
  return card.choices.filter((choice) => choice.isCorrect).map((choice) => choice.text).join("\n");
}

function imageUrl(base64: string): string {
  return `data:${base64.startsWith("iVBORw0KGgo") ? "image/png" : "image/jpeg"};base64,${base64}`;
}

export type EditedCard = { content: CardContentInput; reviewLevel: number | null };

/** Port of `CardEditorWindow`. */
export function CardEditor({ card, onCancel, onSave }: { card: CardRecord | null; onCancel: () => void; onSave: (edited: EditedCard) => void }) {
  const { t } = useI18n();
  const isQcm = card?.type === "qcm";
  const levels = ["0", "1", "2", "3", "4", "5", ...(card && card.reviewLevel > 5 ? [String(card.reviewLevel)] : [])];
  const [level, setLevel] = useState(String(card?.reviewLevel ?? 0));
  const [question, setQuestion] = useState(card?.question ?? "");
  const [image, setImage] = useState<string | null>(card?.imageData ?? null);
  const [type, setType] = useState<"card" | "qcm">(isQcm ? "qcm" : "card");
  const [choices, setChoices] = useState(isQcm ? formatChoices(card!.choices) : "");
  const [answer, setAnswer] = useState(!card || (isQcm && card.answer.trim() === derivedAnswer(card)) ? "" : card.answer);
  const [answerImage, setAnswerImage] = useState<string | null>(card?.answerImageData ?? null);
  const [explanation, setExplanation] = useState(card?.explanation ?? "");
  const [language, setLanguage] = useState(card?.language ?? "");
  const [tags, setTags] = useState(card ? card.tags.join("\n") : "");
  const [validation, setValidation] = useState<string | null>(null);

  async function chooseImage(set: (value: string) => void) {
    const path = await open({
      multiple: false,
      directory: false,
      title: t("CardImageChoose"),
      filters: [{ name: "Images PNG/JPEG", extensions: ["png", "jpg", "jpeg"] }],
    });
    if (typeof path !== "string") return;
    const data = await invoke<string | null>("read_card_image", { path });
    if (!data) {
      setValidation(t("CardImageInvalid"));
      return;
    }
    set(data);
    setValidation(null);
  }

  async function save() {
    if (card && !/^[0-9]+$/.test(level)) {
      setValidation(t("CardEditorLevelInvalid"));
      return;
    }
    const content: CardContentInput = {
      question,
      answer,
      explanation,
      language,
      tags: tags.split(/[\r\n]/).map((tag) => tag.trim()).filter((tag) => tag.length > 0),
      type,
      choices: type === "qcm" ? parseChoices(choices) : [],
      imageData: image,
      answerImageData: answerImage,
    };
    const error = await invoke<string | null>("validate_card_content", { content });
    if (error) {
      setValidation(t(error));
      return;
    }
    onSave({ content, reviewLevel: card ? Number(level) : null });
  }

  return (
    <Modal title={t("ApplicationTitle")} width={620} height={700} onClose={onCancel}>
      <div className="card-editor">
        <div className="card-editor-scroll">
          <h1 className="page-title">{t(card ? "EditCardTitle" : "CreateCardTitle")}</h1>
          {card && (
            <div>
              <label className="field-label editor-label" htmlFor="card-level">
                {t("CardReviewLevelLabel")}
              </label>
              <input id="card-level" className="input" list="card-levels" value={level} onChange={(event) => setLevel(event.target.value)} />
              <datalist id="card-levels">
                {levels.map((value) => (
                  <option key={value} value={value} />
                ))}
              </datalist>
              <p className="caption" style={{ marginTop: 6 }}>
                {t("CardReviewLevelHint")}
              </p>
            </div>
          )}
          <label className="field-label editor-label" style={{ marginTop: 18 }} htmlFor="card-question">
            {t("Question")}
          </label>
          <textarea id="card-question" className="input" style={{ minHeight: 96 }} value={question} onChange={(event) => setQuestion(event.target.value)} />
          <span className="field-label editor-label">{t("CardImageLabel")}</span>
          <p className="caption" style={{ marginBottom: 8 }}>
            {t("CardImageHint")}
          </p>
          {image && <img className="editor-image-preview" src={imageUrl(image)} alt="" />}
          <div className="row gap-8">
            <button className="btn btn-secondary" style={{ minWidth: 130 }} onClick={() => void chooseImage(setImage)}>
              {t("CardImageChoose")}
            </button>
            <button className="btn btn-secondary" style={{ minWidth: 130 }} disabled={!image} onClick={() => setImage(null)}>
              {t("CardImageRemove")}
            </button>
          </div>
          <label className="field-label editor-label" htmlFor="card-type">
            {t("CardTypeLabel")}
          </label>
          <select id="card-type" className="select" style={{ minHeight: 38 }} value={type} onChange={(event) => setType(event.target.value as "card" | "qcm")}>
            <option value="card">{t("CardTypeCard")}</option>
            <option value="qcm">{t("CardTypeQcm")}</option>
          </select>
          {type === "qcm" && (
            <div>
              <label className="field-label editor-label" htmlFor="card-choices">
                {t("CardChoicesLabel")}
              </label>
              <p className="caption" style={{ marginBottom: 6 }}>
                {t("CardChoicesHint")}
              </p>
              <textarea id="card-choices" className="input" style={{ minHeight: 110 }} value={choices} onChange={(event) => setChoices(event.target.value)} />
            </div>
          )}
          <label className="field-label editor-label" htmlFor="card-answer">
            {t("Answer")}
          </label>
          {type === "qcm" && (
            <p className="caption" style={{ marginBottom: 6 }}>
              {t("CardQcmAnswerHint")}
            </p>
          )}
          <textarea id="card-answer" className="input" style={{ minHeight: 96 }} value={answer} onChange={(event) => setAnswer(event.target.value)} />
          <span className="field-label editor-label">{t("AnswerImageLabel")}</span>
          <p className="caption" style={{ marginBottom: 8 }}>
            {t("AnswerImageHint")}
          </p>
          {answerImage && <img className="editor-image-preview" src={imageUrl(answerImage)} alt="" />}
          <div className="row gap-8">
            <button className="btn btn-secondary" style={{ minWidth: 130 }} onClick={() => void chooseImage(setAnswerImage)}>
              {t("CardImageChoose")}
            </button>
            <button className="btn btn-secondary" style={{ minWidth: 130 }} disabled={!answerImage} onClick={() => setAnswerImage(null)}>
              {t("CardImageRemove")}
            </button>
          </div>
          <label className="field-label editor-label" htmlFor="card-explanation">
            {t("CardExplanationLabel")}
          </label>
          <textarea id="card-explanation" className="input" style={{ minHeight: 72 }} value={explanation} onChange={(event) => setExplanation(event.target.value)} />
          <label className="field-label editor-label" htmlFor="card-language">
            {t("CardLanguageLabel")}
          </label>
          <input id="card-language" className="input" style={{ minHeight: 38 }} value={language} onChange={(event) => setLanguage(event.target.value)} />
          <label className="field-label editor-label" htmlFor="card-tags">
            {t("CardTagsLabel")}
          </label>
          <p className="caption" style={{ marginBottom: 6 }}>
            {t("CardTagsHint")}
          </p>
          <textarea id="card-tags" className="input" style={{ minHeight: 72 }} value={tags} onChange={(event) => setTags(event.target.value)} />
          {validation && (
            <p className="validation-text" style={{ marginTop: 12 }} role="alert">
              {validation}
            </p>
          )}
        </div>
        <div className="dialog-actions" style={{ marginTop: 18 }}>
          <button className="btn btn-secondary" style={{ minWidth: 100 }} onClick={onCancel}>
            {t("Cancel")}
          </button>
          <button className="btn btn-primary" style={{ minWidth: 100 }} onClick={() => void save()}>
            {t("Save")}
          </button>
        </div>
      </div>
    </Modal>
  );
}
