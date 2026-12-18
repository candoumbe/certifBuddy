import { useCallback, useEffect, useMemo, useState } from "react";
import { ask } from "@tauri-apps/plugin-dialog";
import { api, showMessage, showStorageError, type CardRecord, type PackageSummary, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Glyph } from "../icons";
import { Modal } from "../components/Modal";
import { CardContent } from "../components/CardContent";
import { CardEditor, type EditedCard } from "../components/CardEditor";

const MAXIMUM_CARDS = 5000;

function searchText(card: CardRecord): string {
  const choices = card.choices.map((choice) => `${choice.isCorrect ? "✓ " : "○ "}${choice.text}`).join("\n");
  return `${card.question} ${card.answer} ${card.explanation ?? ""} ${card.language ?? ""} ${card.tags.join(", ")} ${choices}`.toLocaleLowerCase();
}

/** Port of `PackageQuestionsWindow`. */
export function PackageQuestionsDialog({ summary, onClose }: { summary: PackageSummary; snapshot: Snapshot; onClose: () => void }) {
  const { t, f, language } = useI18n();
  const pkg = summary.package;
  const [cards, setCards] = useState<CardRecord[]>([]);
  const [loadFailed, setLoadFailed] = useState(false);
  const [query, setQuery] = useState("");
  const [levelFilter, setLevelFilter] = useState(-1);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [editing, setEditing] = useState<CardRecord | "new" | null>(null);

  const refresh = useCallback(
    async (preferredId?: string) => {
      try {
        setCards(await api.packageCards(pkg.id));
        setLoadFailed(false);
        if (preferredId !== undefined) setSelectedId(preferredId);
      } catch (error) {
        setCards([]);
        setLoadFailed(true);
        await showStorageError("PackageCardsNotLoaded", error, language);
      }
    },
    [pkg.id, language],
  );

  useEffect(() => {
    void refresh();
  }, [refresh]);

  const visible = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase();
    return cards
      .filter((card) => levelFilter < 0 || (levelFilter === 5 ? card.reviewLevel >= 5 : card.reviewLevel === levelFilter))
      .filter((card) => searchText(card).includes(needle));
  }, [cards, query, levelFilter]);
  const selected = visible.find((card) => card.id === selectedId) ?? null;

  const status = loadFailed
    ? t("PackageCardsNotLoaded")
    : cards.length === 0
      ? t("PackageHasNoCards")
      : visible.length === 0
        ? t("NoCardsMatchSearch")
        : "";

  async function saveEdited(edited: EditedCard) {
    const target = editing;
    setEditing(null);
    try {
      if (target === "new") {
        const id = await api.createCard(pkg.id, edited.content);
        await refresh(id);
      } else if (target) {
        if (!(await api.updateCard(target.id, edited.content, edited.reviewLevel, true))) {
          await showMessage(t("CardEditStale"), t("CardEditorInvalidTitle"), "warning");
          await refresh();
          return;
        }
        await refresh(target.id);
      }
    } catch (error) {
      if (typeof error === "object" && error && (error as { code?: string }).code === "cardLimit") {
        await showMessage(t("CardLimitReached"), t("CardEditorInvalidTitle"), "warning");
      } else {
        await showStorageError("CardNotSaved", error, language);
      }
      await refresh();
    }
  }

  function edit() {
    if (!selected) return;
    if (selected.deckContent) {
      void showMessage(t("DeckEditSource"), t("EditCard"), "info");
      return;
    }
    setEditing(selected);
  }

  async function remove() {
    if (!selected) return;
    const confirmed = await ask(f("ConfirmDeleteCardMessage", selected.question), { title: t("ConfirmDeleteTitle"), kind: "warning" });
    if (!confirmed) return;
    try {
      if (!(await api.deleteCard(pkg.id, selected.id))) {
        await showMessage(t("CardMissing"), t("DeleteFailed"), "warning");
      }
      await refresh();
    } catch (error) {
      await showStorageError("CardNotDeleted", error, language);
    }
  }

  return (
    <Modal title={t("PackageCardsHeading")} width={850} height={680} onClose={onClose}>
      <div className="questions-window">
        <div>
          <h1 className="page-title">{pkg.name}</h1>
          {pkg.language?.trim() && (
            <p className="secondary-text" style={{ marginTop: 6 }}>
              {t("LanguagePrefix") + pkg.language}
            </p>
          )}
        </div>
        <div className="row gap-8" style={{ marginTop: 16 }}>
          <button className="btn btn-primary" disabled={loadFailed || cards.length >= MAXIMUM_CARDS} onClick={() => setEditing("new")}>
            {t("AddCard")}
          </button>
          <button
            className="btn btn-secondary"
            disabled={!selected || !!selected.deckContent}
            title={selected?.deckContent ? t("DeckEditSource") : undefined}
            onClick={edit}
          >
            {t("EditCard")}
          </button>
          <button className="btn btn-destructive" disabled={!selected} onClick={() => void remove()}>
            {t("Delete")}
          </button>
        </div>
        <div className="row" style={{ marginTop: 14, flexWrap: "nowrap", alignItems: "center" }}>
          <div className="search-field">
            <Glyph name="search" size={14} />
            <input className="input" placeholder={t("SearchCards")} aria-label={t("SearchCards")} value={query} onChange={(event) => setQuery(event.target.value)} />
          </div>
          <select
            className="select"
            style={{ marginLeft: 12, width: "auto", minWidth: 160, minHeight: 38 }}
            aria-label={t("FilterCardsByLevel")}
            title={t("FilterCardsByLevel")}
            value={levelFilter}
            onChange={(event) => setLevelFilter(Number(event.target.value))}
          >
            <option value={-1}>{t("AllCardLevels")}</option>
            {[0, 1, 2, 3, 4].map((value) => (
              <option key={value} value={value}>
                {value}
              </option>
            ))}
            <option value={5}>{t("CardReviewLevel5Plus")}</option>
          </select>
        </div>
        <p className="secondary-text" style={{ margin: "14px 0 8px" }}>
          {status}
        </p>
        <div className="questions-list" role="listbox" aria-label={t("PackageCardsHeading")}>
          {visible.map((card) => (
            <div
              key={card.id}
              role="option"
              tabIndex={0}
              aria-selected={card.id === selectedId}
              className="card-list-item"
              onClick={() => setSelectedId(card.id)}
            >
              <p className="secondary-text" style={{ marginBottom: 8 }}>
                {t("CardReviewLevelPrefix")}
                {card.reviewLevel}
              </p>
              <CardContent card={card} showAnswer />
              <p className="caption" style={{ marginTop: 4 }}>
                {t("CardTagsPrefix")}
                {card.tags.join(", ")}
              </p>
            </div>
          ))}
        </div>
        <div className="dialog-actions" style={{ marginTop: 12 }}>
          <button className="btn btn-secondary" onClick={onClose}>
            {t("Close")}
          </button>
        </div>
      </div>
      {editing && <CardEditor card={editing === "new" ? null : editing} onCancel={() => setEditing(null)} onSave={(edited) => void saveEdited(edited)} />}
    </Modal>
  );
}
