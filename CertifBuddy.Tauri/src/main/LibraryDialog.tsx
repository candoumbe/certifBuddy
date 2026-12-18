import { useCallback, useEffect, useMemo, useState } from "react";
import { showStorageError, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Glyph } from "../icons";
import { Modal } from "../components/Modal";
import {
  transferApi,
  transferErrorMessage,
  type ImportedCardView,
  type LibraryEntry,
  type LibraryStatus,
} from "../transferApi";
import { CardDetails } from "./ImportPreviewDialog";
import "./transfers.css";

type LibraryItem = {
  entry: LibraryEntry;
  canDownload: boolean;
  downloadedLabel: string;
  downloadLabel: string;
  isDownloaded: boolean;
  downloadAccessibleName: string;
  viewCardsAccessibleName: string;
};

/** Port of `LibraryWindow`: lists the bundled certification packages and imports them. */
export function LibraryDialog({
  onClose,
  onPackageAdded,
}: {
  snapshot: Snapshot;
  onClose: () => void;
  /** `library.PackagesChanged += packageId => RefreshPackageList(packageId)`. */
  onPackageAdded: (packageId: string) => void;
}) {
  const { t, f, language } = useI18n();
  const [entries, setEntries] = useState<LibraryEntry[] | null>(null);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [status, setStatus] = useState<LibraryStatus | null>(null);
  const [statusOverride, setStatusOverride] = useState<string | null>(null);
  const [query, setQuery] = useState("");
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [viewing, setViewing] = useState<LibraryEntry | null>(null);

  /** `RefreshLibraryList`: reads the links of the store; failures disable every download. */
  const refreshLinks = useCallback(async (): Promise<LibraryStatus | null> => {
    try {
      const current = await transferApi.libraryStatus();
      setStatus(current);
      setStatusOverride(null);
      return current;
    } catch (error) {
      await showStorageError("PackageListNotLoaded", error, language);
      setStatus(null);
      setStatusOverride(t("PackageListNotLoaded"));
      return null;
    }
  }, [language, t]);

  useEffect(() => {
    let closed = false;
    transferApi
      .loadLibrary(language)
      .then(async (loaded) => {
        if (closed) return;
        setLoading(false);
        setEntries(loaded);
        await refreshLinks();
      })
      .catch((error: unknown) => {
        if (closed) return;
        setLoading(false);
        setLoadError(transferErrorMessage(error));
      });
    return () => {
      closed = true;
    };
    // The catalog is read once when the window opens, like v1 `EnsureLibraryLoaded`.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const items = useMemo<LibraryItem[]>(() => {
    if (!entries) return [];
    const installed = new Set(status?.packageIds.map((id) => id.toLowerCase()) ?? []);
    return entries.map((entry) => {
      const isDownloaded =
        (status !== null && entry.id in status.links) || (entry.uid !== null && status !== null && installed.has(entry.uid.toLowerCase()));
      return {
        entry,
        canDownload: status !== null && !isDownloaded,
        downloadedLabel: isDownloaded ? t("LibraryDownloaded") : "",
        downloadLabel: t(isDownloaded ? "LibraryDownloaded" : "LibraryDownload"),
        isDownloaded,
        downloadAccessibleName: f(isDownloaded ? "LibraryDownloadedOf" : "LibraryDownloadOf", entry.title),
        viewCardsAccessibleName: f("LibraryViewCardsOf", entry.title),
      };
    });
  }, [entries, status, t, f]);

  const needle = query.trim().toLocaleLowerCase();
  const visible = items.filter((item) => item.entry.title.toLocaleLowerCase().includes(needle));

  function libraryStatusText(): string {
    if (loading) return t("LibraryLoading");
    if (loadError !== null) return f("LibraryLoadFailed", loadError);
    if (!entries) return "";
    return items.length === 0 ? t("LibraryEmpty") : visible.length === 0 ? t("LibraryNoMatch") : "";
  }

  async function download(item: LibraryItem) {
    if (!item.canDownload) return;
    try {
      const created = await transferApi.downloadLibraryPackage(item.entry.id);
      onPackageAdded(created.id);
      await refreshLinks();
      setStatusOverride(f("LibraryDownloadCompleted", created.name));
    } catch (error) {
      await showStorageError("PackageSaveFailed", error, language);
      await refreshLinks();
    }
  }

  const heading = entries ? `${t("LibraryPackagesHeading")} (${items.length})` : t("LibraryPackagesHeading");

  return (
    <Modal title={t("LibraryHeading")} width={900} height={720} onClose={onClose}>
      <div className="library-window">
        <h1 className="page-title">{t("LibraryHeading")}</h1>
        <p className="page-subtitle" style={{ marginTop: 6 }}>
          {t("LibraryDescription")}
        </p>
        <section className="card library-card">
          <h2 className="section-heading" style={{ marginBottom: 14 }}>
            {heading}
          </h2>
          <div className="search-field" style={{ marginBottom: 12, flex: "none" }}>
            <Glyph name="search" size={14} />
            <input
              className="input"
              placeholder={t("SearchLibrary")}
              aria-label={t("SearchLibrary")}
              value={query}
              onChange={(event) => {
                setQuery(event.target.value);
                setStatusOverride(null);
              }}
            />
          </div>
          <p className="secondary-text" style={{ marginBottom: 8 }} aria-live="polite">
            {loading ? t("LibraryLoading") : (statusOverride ?? libraryStatusText())}
          </p>
          <div className="list-box library-list" role="listbox" aria-label={t("LibraryPackagesHeading")}>
            {visible.map((item) => (
              <div
                key={item.entry.id}
                role="option"
                tabIndex={0}
                aria-selected={item.entry.id === selectedId}
                aria-label={item.entry.title}
                className="list-item"
                onClick={() => setSelectedId(item.entry.id)}
              >
                <div className="library-row">
                  <div className="library-row-text">
                    <div className="body-text nowrap" style={{ fontWeight: 500 }} title={item.entry.title}>
                      {item.entry.title}
                    </div>
                    <div style={{ marginTop: 2 }}>
                      <span className="caption">
                        {f(item.entry.cardCount === 1 ? "PackageCardCount" : "PackageCardCountPlural", item.entry.cardCount)}
                      </span>
                      {item.downloadedLabel && (
                        <span className="caption" style={{ marginLeft: 8, color: "var(--MagellanSuccessBrush)", fontWeight: 600 }}>
                          {item.downloadedLabel}
                        </span>
                      )}
                    </div>
                  </div>
                  <div className="library-row-actions">
                    <button
                      className="btn btn-secondary"
                      title={item.viewCardsAccessibleName}
                      aria-label={item.viewCardsAccessibleName}
                      onClick={(event) => {
                        event.stopPropagation();
                        setViewing(item.entry);
                      }}
                    >
                      {t("LibraryViewCards")}
                    </button>
                    <button
                      className="btn btn-primary library-download"
                      disabled={!item.canDownload}
                      title={item.downloadAccessibleName}
                      aria-label={item.downloadAccessibleName}
                      onClick={(event) => {
                        event.stopPropagation();
                        void download(item);
                      }}
                    >
                      <Glyph name={item.isDownloaded ? "check" : "download"} size={12} />
                      <span style={{ marginLeft: 8 }}>{item.downloadLabel}</span>
                    </button>
                  </div>
                </div>
              </div>
            ))}
          </div>
        </section>
        <div className="dialog-actions" style={{ marginTop: 16 }}>
          <button className="btn btn-secondary" onClick={onClose}>
            {t("Close")}
          </button>
        </div>
      </div>
      {viewing && <LibraryCardsDialog entry={viewing} onClose={() => setViewing(null)} />}
    </Modal>
  );
}

/** Port of `LibraryCardsWindow`: read-only preview of a library package before it is imported. */
function LibraryCardsDialog({ entry, onClose }: { entry: LibraryEntry; onClose: () => void }) {
  const { t, f } = useI18n();
  const [cards, setCards] = useState<ImportedCardView[]>([]);

  useEffect(() => {
    transferApi
      .libraryCards(entry.id)
      .then(setCards)
      .catch(() => setCards([]));
  }, [entry.id]);

  return (
    <Modal title={`${t("LibraryCardsTitle")} — ${entry.title}`} width={820} height={720} onClose={onClose}>
      <div className="transfer-window library-cards-window">
        <div style={{ marginBottom: 12 }}>
          <h2 className="section-heading">{entry.title}</h2>
          <p className="secondary-text" style={{ marginTop: 4 }}>
            {f(entry.cardCount === 1 ? "PackageCardCount" : "PackageCardCountPlural", entry.cardCount)}
          </p>
        </div>
        <div className="transfer-list" role="list" aria-label={t("LibraryCardsTitle")}>
          {cards.map((card, index) => (
            <div key={index} role="listitem" className="card-list-item">
              <p className="body-text semibold">{f("CardLabel", index + 1)}</p>
              <p className="body-text semibold" style={{ margin: "8px 0 3px" }}>
                {t("Question")}
              </p>
              <p className="body-text pre-wrap">{card.question}</p>
              {card.hasImage && (
                <p className="caption" style={{ marginTop: 5 }}>
                  {t("CardImageAttached")}
                </p>
              )}
              {card.isQcm && (
                <p className="body-text pre-wrap" style={{ marginTop: 6 }}>
                  <span className="semibold">{t("QcmTypePrefix")}</span>
                  {"\n"}
                  {card.choicesDisplay}
                </p>
              )}
              {card.answer.trim() !== "" && (
                <>
                  <p className="body-text semibold" style={{ margin: "8px 0 3px" }}>
                    {t("Answer")}
                  </p>
                  <p className="body-text pre-wrap">{card.answer}</p>
                </>
              )}
              {card.hasAnswerImage && (
                <p className="caption" style={{ marginTop: 5 }}>
                  {t("AnswerImageAttached")}
                </p>
              )}
              <CardDetails card={card} showQcm={false} />
            </div>
          ))}
        </div>
        <div className="dialog-actions" style={{ marginTop: 16 }}>
          <button className="btn btn-secondary" style={{ width: 100 }} onClick={onClose} data-autofocus>
            {t("Close")}
          </button>
        </div>
      </div>
    </Modal>
  );
}
