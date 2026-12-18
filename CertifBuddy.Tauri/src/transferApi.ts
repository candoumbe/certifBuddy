import { invoke } from "@tauri-apps/api/core";
import type { Language } from "./i18n";

/** `DeckImportPreviewWindow` data: the change summary of a pending `.bdeck` import. */
export type DeckImportPreview = { token: string; title: string; added: number; modified: number; removed: number };

/** A card as shown by `ImportPreviewWindow` and `LibraryCardsWindow`. */
export type ImportedCardView = {
  question: string;
  answer: string;
  explanation: string | null;
  language: string | null;
  tagsDisplay: string;
  isQcm: boolean;
  choicesDisplay: string;
  hasImage: boolean;
  hasAnswerImage: boolean;
};

export type ImportedPackageView = { title: string; cards: ImportedCardView[] };

export type ReviewedCardInput = { question: string; answer: string; isExcluded: boolean };

export type LibraryEntry = { id: string; title: string; uid: string | null; cardCount: number };

export type LibraryStatus = { links: Record<string, string>; packageIds: string[] };

/**
 * Error codes of the transfer commands; errors without code are storage errors.
 * The message of a coded error is the detail v1 shows in its dedicated message box.
 */
export type TransferErrorCode =
  | "importFailed"
  | "packageNameInvalid"
  | "templateSaveFailed"
  | "exportFailed"
  | "libraryLoadFailed";

export function transferErrorCode(error: unknown): TransferErrorCode | null {
  return typeof error === "object" && error !== null && "code" in error
    ? ((error as { code?: TransferErrorCode }).code ?? null)
    : null;
}

export function transferErrorMessage(error: unknown): string {
  return typeof error === "object" && error !== null && "message" in error
    ? String((error as { message: unknown }).message)
    : String(error);
}

export const transferApi = {
  importPackageFile: (path: string, language: Language) =>
    invoke<DeckImportPreview>("import_package_file", { path, language }),
  applyPackageImport: (token: string) => invoke<string>("apply_package_import", { token }),
  cancelPackageImport: (token: string) => invoke<void>("cancel_package_import", { token }),
  pendingImportView: (token: string) => invoke<ImportedPackageView>("pending_import_view", { token }),
  confirmImportReview: (token: string, name: string, cards: ReviewedCardInput[], language: Language) =>
    invoke<string>("confirm_import_review", { token, name, cards, language }),
  saveImportTemplate: (path: string) => invoke<void>("save_import_template", { path }),
  exportPackageFile: (packageId: string, path: string) => invoke<boolean>("export_package_file", { packageId, path }),
  loadLibrary: (language: Language) => invoke<LibraryEntry[]>("load_library", { language }),
  libraryStatus: () => invoke<LibraryStatus>("library_status"),
  libraryCards: (id: string) => invoke<ImportedCardView[]>("library_cards", { id }),
  downloadLibraryPackage: (id: string) => invoke<{ id: string; name: string }>("download_library_package", { id }),
};
