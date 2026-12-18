import { open, save } from "@tauri-apps/plugin-dialog";
import { showMessage, showStorageError, type PackageSummary, type Snapshot } from "../api";
import { format, text, type Language } from "../i18n";
import {
  transferApi,
  transferErrorCode,
  transferErrorMessage,
  type DeckImportPreview,
  type ImportedPackageView,
} from "../transferApi";

/** Modal requests rendered by `<TransferHost/>`, standing in for the v1 `ShowDialog` calls. */
export type TransferRequest =
  | { kind: "deckImport"; preview: DeckImportPreview; resolve: (confirmed: boolean) => void }
  | { kind: "importReview"; token: string; view: ImportedPackageView; resolve: (packageId: string | null) => void };

let current: TransferRequest | null = null;
const listeners = new Set<() => void>();

function setRequest(request: TransferRequest | null): void {
  current = request;
  listeners.forEach((listener) => listener());
}

export function subscribeTransferRequests(listener: () => void): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

export function currentTransferRequest(): TransferRequest | null {
  return current;
}

/** Called by the host when a dialog closes. */
export function completeTransferRequest(): void {
  setRequest(null);
}

function showDeckImportPreview(preview: DeckImportPreview): Promise<boolean> {
  return new Promise((resolve) => setRequest({ kind: "deckImport", preview, resolve }));
}

/**
 * Opens the `ImportPreviewWindow` port for a pending import (correction and exclusion of cards
 * before creating a package). v1 keeps this window but its `.bdeck` import no longer opens it.
 */
export async function showImportReview(token: string, language: Language): Promise<string | null> {
  let view: ImportedPackageView;
  try {
    view = await transferApi.pendingImportView(token);
  } catch (error) {
    await showStorageError("PackageSaveFailed", error, language);
    return null;
  }
  return new Promise((resolve) => setRequest({ kind: "importReview", token, view, resolve }));
}

/** Converts a WPF filter (`Label|*.a;*.b`) to dialog filters. */
function dialogFilters(filter: string): { name: string; extensions: string[] }[] {
  const parts = filter.split("|");
  const filters = [];
  for (let index = 0; index + 1 < parts.length; index += 2) {
    filters.push({ name: parts[index], extensions: parts[index + 1].split(";").map((pattern) => pattern.replace(/^\*\./, "")) });
  }
  return filters;
}

/** `SaveFileDialog.AddExtension`: appends the default extension when the name has none. */
function withDefaultExtension(path: string, extension: string): string {
  const name = path.split(/[\\/]/).pop() ?? path;
  return name.includes(".") ? path : path + extension;
}

/** `string.Join("_", name.Split(Path.GetInvalidFileNameChars()))` on Windows. */
function safeFileName(name: string): string {
  // eslint-disable-next-line no-control-regex
  return name.replace(/["<>|\u0000-\u001f:*?\\/]/g, "_");
}

/**
 * `ImportPackage_Click` and `ImportDeckV2`. Returns the id of the imported package, which v1
 * then selects in the list (`RefreshPackageList(records.Package.Id)`).
 */
export async function importPackage(_snapshot: Snapshot, language: Language): Promise<string | null> {
  const path = await open({
    title: text("SelectImportFileTitle", language),
    filters: dialogFilters(text("ImportFileFilter", language)),
    multiple: false,
    directory: false,
  });
  if (typeof path !== "string") return null;

  let preview: DeckImportPreview;
  try {
    preview = await transferApi.importPackageFile(path, language);
  } catch (error) {
    if (transferErrorCode(error) === "importFailed") {
      await showMessage(transferErrorMessage(error), text("ImportFailedTitle", language), "error");
    } else {
      await showStorageError("PackageSaveFailed", error, language);
    }
    return null;
  }

  if (!(await showDeckImportPreview(preview))) {
    await transferApi.cancelPackageImport(preview.token);
    return null;
  }

  try {
    return await transferApi.applyPackageImport(preview.token);
  } catch (error) {
    await showStorageError("PackageSaveFailed", error, language);
    return null;
  }
}

/** `DownloadImportTemplate_Click`. */
export async function downloadTemplate(language: Language): Promise<void> {
  const chosen = await save({
    title: text("TemplateSaveTitle", language),
    filters: dialogFilters(text("DeckSourceFileFilter", language)),
    defaultPath: text("TemplateFileName", language),
  });
  if (!chosen) return;
  try {
    await transferApi.saveImportTemplate(withDefaultExtension(chosen, ".yaml"));
  } catch (error) {
    await showMessage(
      format("TemplateSaveFailed", language, transferErrorMessage(error)),
      text("SaveErrorTitle", language),
      "error",
    );
  }
}

/** `ExportPackage_Click`. */
export async function exportPackage(summary: PackageSummary, language: Language): Promise<void> {
  const chosen = await save({
    title: text("PackageExportSaveTitle", language),
    filters: dialogFilters(text("ImportFileFilter", language)),
    defaultPath: `certif-buddy-${safeFileName(summary.package.name)}.bdeck`,
  });
  if (!chosen) return;
  try {
    if (!(await transferApi.exportPackageFile(summary.package.id, withDefaultExtension(chosen, ".bdeck")))) {
      await showMessage(text("PackageMissing", language), text("PackageExportFailedTitle", language), "warning");
    }
  } catch (error) {
    if (transferErrorCode(error) === "exportFailed") {
      await showMessage(
        format("PackageExportFailedMessage", language, transferErrorMessage(error)),
        text("PackageExportFailedTitle", language),
        "error",
      );
    } else {
      await showStorageError("PackageNotExported", error, language);
    }
  }
}
