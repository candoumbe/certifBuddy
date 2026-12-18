import { useMemo, useState } from "react";
import { ask } from "@tauri-apps/plugin-dialog";
import { api, showMessage, showStorageError, type PackageSummary, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Glyph } from "../icons";
import { Modal } from "../components/Modal";
import { PackageQuestionsDialog } from "./PackageQuestionsDialog";
import { PackageFrequencyDialog } from "./PackageFrequencyDialog";
import { LibraryDialog } from "./LibraryDialog";
import { downloadTemplate, exportPackage, importPackage } from "./packageTransfers";

function configuredReviewIds(snapshot: Snapshot): string[] {
  const settings = snapshot.settings;
  return settings.reviewPackageIds ?? (settings.activePackageId ? [settings.activePackageId] : []);
}

/** `DateTimeOffset.ToLocalTime().ToString("g")`: short date and time in the interface culture. */
export function formatShortDateTime(value: string, language: string): string {
  return new Date(value).toLocaleString(language === "en" ? "en-US" : "fr-FR", {
    year: "numeric",
    month: language === "en" ? "numeric" : "2-digit",
    day: language === "en" ? "numeric" : "2-digit",
    hour: language === "en" ? "numeric" : "2-digit",
    minute: "2-digit",
  });
}

function RenameDialog({ name, onCancel, onSave }: { name: string; onCancel: () => void; onSave: (value: string) => void }) {
  const { t } = useI18n();
  const [value, setValue] = useState(name);
  const [invalid, setInvalid] = useState(false);
  function save() {
    const trimmed = value.trim();
    if ([...trimmed].length < 1 || [...trimmed].length > 100) {
      setInvalid(true);
      return;
    }
    onSave(trimmed);
  }
  return (
    <Modal title={t("Rename")} width={460} onClose={onCancel}>
      <form
        style={{ padding: 24 }}
        onSubmit={(event) => {
          event.preventDefault();
          save();
        }}
      >
        <label className="field-label" htmlFor="package-name">
          {t("PackageName")}
        </label>
        <input
          id="package-name"
          className="input"
          style={{ marginTop: 8 }}
          value={value}
          title={t("PackageNameTooltip")}
          onChange={(event) => setValue(event.target.value)}
          onFocus={(event) => event.target.select()}
          data-autofocus
        />
        {invalid && (
          <p className="validation-text" style={{ marginTop: 8 }}>
            {t("PackageNameValidation")}
          </p>
        )}
        <div className="dialog-actions" style={{ marginTop: 16 }}>
          <button type="button" className="btn btn-secondary" onClick={onCancel}>
            {t("Cancel")}
          </button>
          <button type="submit" className="btn btn-primary">
            {t("Save")}
          </button>
        </div>
      </form>
    </Modal>
  );
}

export function PackagesPage({ snapshot }: { snapshot: Snapshot }) {
  const { t, f, language } = useI18n();
  const [query, setQuery] = useState("");
  const [onlySelected, setOnlySelected] = useState(false);
  const [browsedId, setBrowsedId] = useState<string | null>(null);
  const [renaming, setRenaming] = useState<PackageSummary | null>(null);
  const [questionsOf, setQuestionsOf] = useState<PackageSummary | null>(null);
  const [frequencies, setFrequencies] = useState(false);
  const [library, setLibrary] = useState(false);
  const [exporting, setExporting] = useState<ReadonlySet<string>>(new Set());
  const reviewIds = configuredReviewIds(snapshot);
  const packages = snapshot.packages;

  const visible = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase();
    return packages
      .filter((summary) => !onlySelected || reviewIds.includes(summary.package.id))
      .filter((summary) => summary.package.name.toLocaleLowerCase().includes(needle));
  }, [packages, onlySelected, reviewIds, query]);

  const selectedId =
    visible.find((item) => item.package.id.toLowerCase() === browsedId?.toLowerCase())?.package.id ??
    visible.find((item) => item.package.id === snapshot.settings.activePackageId)?.package.id ??
    visible[0]?.package.id;

  const status =
    packages.length === 0
      ? t("NoPackagesAvailable")
      : visible.length === 0
        ? onlySelected && reviewIds.length === 0
          ? t("NoReviewPackagesSelected")
          : t("NoPackagesMatchSearch")
        : "";

  /** `UpdateReviewPackageSelection`. */
  async function updateSelection(summary: PackageSummary, removeOnly: boolean) {
    const ids = [...reviewIds];
    const index = ids.indexOf(summary.package.id);
    const alreadySelected = index >= 0;
    if (alreadySelected) ids.splice(index, 1);
    if (removeOnly && !alreadySelected) return;
    if (!alreadySelected) {
      if (ids.length >= 100) {
        await showMessage(t("PackageFrequencyLimit"), t("PackageFrequencies"), "warning");
        return;
      }
      ids.push(summary.package.id);
    }
    let active = snapshot.settings.activePackageId;
    if (!alreadySelected) active = summary.package.id;
    else if (active === summary.package.id) active = ids[0] ?? null;
    try {
      await api.saveReviewSelection(ids, active);
      setBrowsedId(summary.package.id);
    } catch (error) {
      await showStorageError("PackageSelectionNotSaved", error, language);
    }
  }

  async function rename(summary: PackageSummary, name: string) {
    setRenaming(null);
    try {
      if (!(await api.renamePackage(summary.package.id, name))) {
        await showMessage(t("PackageMissing"), t("RenameFailed"), "warning");
      }
      setBrowsedId(summary.package.id);
    } catch (error) {
      await showStorageError("PackageNotRenamed", error, language);
    }
  }

  async function remove(summary: PackageSummary) {
    const confirmed = await ask(f("ConfirmDeleteMessage", summary.package.name), {
      title: t("ConfirmDeleteTitle"),
      kind: "warning",
    });
    if (!confirmed) return;
    try {
      if (!(await api.deletePackage(summary.package.id))) {
        await showMessage(t("PackageMissing"), t("DeleteFailed"), "warning");
      }
    } catch (error) {
      await showStorageError("PackageNotDeleted", error, language);
    }
  }

  const selectedTags = packages.filter((summary) => reviewIds.includes(summary.package.id));

  return (
    <div className="packages-page">
      <h1 className="page-title">{t("PackagesHeading")}</h1>
      <p className="page-subtitle page-subtitle-gap">{t("ImportDescription")}</p>
      <div className="row" style={{ marginTop: 16 }}>
        <button className="btn btn-primary" style={{ margin: "0 8px 8px 0" }} onClick={() =>
            void importPackage(snapshot, language).then((packageId) => {
              if (packageId) setBrowsedId(packageId);
            })
          }>
          {t("ImportPackage")}
        </button>
        <button className="btn btn-secondary" style={{ marginBottom: 8 }} onClick={() => void downloadTemplate(language)}>
          {t("DownloadTemplate")}
        </button>
        <button
          className="btn btn-secondary"
          style={{ margin: "0 0 8px 8px" }}
          aria-label={t("LibraryHeading")}
          onClick={() => setLibrary(true)}
        >
          {t("NavigationLibrary").replace("_", "")}
        </button>
      </div>
      <section className="card packages-card">
        <h2 className="section-heading" style={{ marginBottom: 14 }}>
          {t("SavedPackages")} ({packages.length})
        </h2>
        <div className="row" style={{ marginBottom: 12, flexWrap: "nowrap" }}>
          <div className="search-field">
            <Glyph name="search" size={14} />
            <input
              className="input"
              placeholder={t("SearchPackages")}
              aria-label={t("SearchPackages")}
              value={query}
              onChange={(event) => setQuery(event.target.value)}
            />
          </div>
          <button
            className="btn btn-secondary"
            style={{ marginLeft: 8 }}
            disabled={!onlySelected && reviewIds.length === 0}
            onClick={() => setOnlySelected((value) => !value)}
          >
            {t(onlySelected ? "ShowAllPackages" : "ShowSelectedPackagesOnly")}
          </button>
        </div>
        <div>
          {reviewIds.length >= 2 && (
            <button
              className="btn btn-secondary"
              style={{ marginBottom: 12 }}
              title={t("PackageFrequencyHelp")}
              disabled={reviewIds.length > 100}
              onClick={() => setFrequencies(true)}
            >
              {t("PackageFrequencies")}
            </button>
          )}
          {selectedTags.length > 0 && (
            <div className="selected-tags" aria-label={t("ShowSelectedPackagesOnly")}>
              {selectedTags.map((summary) => (
                <button
                  key={summary.package.id}
                  className="btn tag-selected"
                  title={t("RemovePackageFromReviews")}
                  aria-label={summary.package.name}
                  onClick={() => void updateSelection(summary, true)}
                >
                  <span>{summary.package.name}</span>
                  <Glyph name="close" size={10} style={{ marginLeft: 2 }} />
                </button>
              ))}
            </div>
          )}
          <p className="caption" style={{ marginBottom: 12 }}>
            {t("ReviewPackageSelectionHelp")}
          </p>
        </div>
        <p className="secondary-text" style={{ marginBottom: status ? 8 : 0 }}>
          {status}
        </p>
        <div className="list-box packages-list" role="listbox">
          {visible.map((summary) => {
            const isSelected = reviewIds.includes(summary.package.id);
            const canReview = summary.cardCount > 0 || isSelected;
            const reviewLabel = t(isSelected ? "RemovePackageFromReviews" : "AddPackageToReviews");
            const lastModified = f("PackageLastModified", formatShortDateTime(summary.package.updatedAt, language));
            return (
              <div
                key={summary.package.id}
                role="option"
                tabIndex={0}
                aria-selected={summary.package.id === selectedId}
                className="list-item"
                onClick={() => setBrowsedId(summary.package.id)}
              >
                <div className={isSelected ? "package-row selected-for-review" : "package-row"}>
                  <div className="package-row-text">
                    <div className="body-text nowrap" style={{ fontWeight: 500 }} title={summary.package.name}>
                      {summary.package.name}
                    </div>
                    <div className="caption nowrap" style={{ marginTop: 2 }} title={lastModified}>
                      {lastModified}
                    </div>
                    <div style={{ marginTop: 2 }}>
                      <span className="caption">
                        {f(summary.cardCount === 1 ? "PackageCardCount" : "PackageCardCountPlural", summary.cardCount)}
                      </span>
                      {isSelected && (
                        <span className="caption" style={{ marginLeft: 8, color: "var(--MagellanSuccessBrush)", fontWeight: 600 }}>
                          {t("ReviewPackageSelected")}
                        </span>
                      )}
                    </div>
                  </div>
                  <div className="package-row-actions">
                    <button
                      className="btn btn-primary btn-icon"
                      disabled={!canReview}
                      title={reviewLabel}
                      aria-label={reviewLabel}
                      onClick={(event) => {
                        event.stopPropagation();
                        if (summary.cardCount === 0 && !isSelected) return;
                        void updateSelection(summary, false);
                      }}
                    >
                      <Glyph name={isSelected ? "check" : "add"} size={15} />
                    </button>
                    <button
                      className="btn btn-secondary btn-small"
                      title={t("ManageQuestions")}
                      aria-label={t("ManageQuestions")}
                      onClick={(event) => {
                        event.stopPropagation();
                        setQuestionsOf(summary);
                      }}
                    >
                      {t("PackageCardsAction")}
                    </button>
                    <button
                      className="btn btn-secondary btn-icon"
                      title={t("ExportPackage")}
                      aria-label={t("ExportPackage")}
                      disabled={exporting.has(summary.package.id)}
                      onClick={(event) => {
                        event.stopPropagation();
                        const id = summary.package.id;
                        setExporting((current) => new Set(current).add(id));
                        void exportPackage(summary, language).finally(() =>
                          setExporting((current) => {
                            const next = new Set(current);
                            next.delete(id);
                            return next;
                          }),
                        );
                      }}
                    >
                      <Glyph name="download" size={15} />
                    </button>
                    <button
                      className="btn btn-secondary btn-icon"
                      title={t("Rename")}
                      aria-label={t("Rename")}
                      onClick={(event) => {
                        event.stopPropagation();
                        setRenaming(summary);
                      }}
                    >
                      <Glyph name="rename" size={15} />
                    </button>
                    <button
                      className="btn btn-destructive btn-icon"
                      title={t("Delete")}
                      aria-label={t("Delete")}
                      onClick={(event) => {
                        event.stopPropagation();
                        void remove(summary);
                      }}
                    >
                      <Glyph name="delete" size={15} />
                    </button>
                  </div>
                </div>
              </div>
            );
          })}
        </div>
      </section>
      {renaming && <RenameDialog name={renaming.package.name} onCancel={() => setRenaming(null)} onSave={(name) => void rename(renaming, name)} />}
      {questionsOf && <PackageQuestionsDialog summary={questionsOf} snapshot={snapshot} onClose={() => setQuestionsOf(null)} />}
      {frequencies && <PackageFrequencyDialog snapshot={snapshot} reviewIds={reviewIds} onClose={() => setFrequencies(false)} />}
      {library && <LibraryDialog snapshot={snapshot} onPackageAdded={setBrowsedId} onClose={() => setLibrary(false)} />}
    </div>
  );
}
