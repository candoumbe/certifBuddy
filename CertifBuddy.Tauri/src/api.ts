import { invoke } from "@tauri-apps/api/core";
import { message } from "@tauri-apps/plugin-dialog";
import { format, text, type Language } from "./i18n";

export type ManualReviewMode = "oneQuestion" | "series" | "infinite";

export type DailyReviewSlot = { time: string; questions: number };

export type AppSettings = {
  activePackageId: string | null;
  intervalSeconds: number;
  assistantEnabled: boolean;
  uiLanguage: Language;
  monitorDeviceId: string | null;
  positionX: number | null;
  positionY: number | null;
  questionsPerSeries: number;
  avatarPresetId: string;
  companionWanderingEnabled: boolean;
  useFixedSchedule: boolean;
  dailyReviewSlots: DailyReviewSlot[] | null;
  pauseDuringTeamsMeetings: boolean;
  reviewSnoozeMinutes: number;
  reviewPackageIds: string[] | null;
  launchAtStartup: boolean;
  uiTheme: "system" | "light" | "dark";
  reviewPackagePercentages: Record<string, number> | null;
  avatarSizePercent: number;
  bubbleSizePercent: number;
  autoHideCompanionAfterSeries: boolean;
  clickReviewMode: ManualReviewMode;
};

export type PackageRecord = {
  id: string;
  name: string;
  createdAt: string;
  updatedAt: string;
  language: string | null;
};

export type PackageSummary = { package: PackageRecord; cardCount: number };

export type CardChoice = { text: string; isCorrect: boolean };

export type DeckOption = { Id: string; Label: string };
export type DeckElement =
  | { $kind: "image"; Id: string; Kind: 0; Section: 0 | 1; AssetName: string; Alt: string | null; ImageData: string }
  | { $kind: "checkbox"; Id: string; Kind: 1; Section: 0; Label: string; Expected: boolean | null }
  | {
      $kind: "choice";
      Id: string;
      Kind: 2 | 3;
      Section: 0;
      Label: string | null;
      Options: DeckOption[];
      Expected: string | null;
      Layout?: 0 | 1;
    };
export type DeckCard = {
  Uid: string;
  Instructions: string | null;
  Question: string | null;
  Answer: string | null;
  Elements: DeckElement[];
  Tags: string[];
};

export type CardRecord = {
  id: string;
  uid: string;
  packageId: string;
  position: number;
  question: string;
  answer: string;
  explanation: string | null;
  language: string | null;
  createdAt: string;
  tags: string[];
  reviewLevel: number;
  type: "card" | "qcm";
  choices: CardChoice[];
  imageData: string | null;
  answerImageData: string | null;
  deckContent: DeckCard | null;
};

export type CardContentInput = {
  question: string;
  answer: string;
  explanation: string | null;
  language: string | null;
  tags: string[];
  type: "card" | "qcm";
  choices: CardChoice[];
  imageData: string | null;
  answerImageData: string | null;
};

export type DisplayState = "visible" | "hidden" | "invitation" | "question" | "paused";

export type Snapshot = {
  language: Language;
  theme: AppSettings["uiTheme"];
  avatarPresetId: string;
  avatarSizePercent: number;
  bubbleSizePercent: number;
  settings: AppSettings;
  packages: PackageSummary[];
  home: {
    assistantStatus: string;
    activePackageStatus: string;
    nextSeriesStatus: string;
    reviewSummary: string;
    teamsFailureVisible: boolean;
    packageHintVisible: boolean;
    startEnabled: boolean;
    pauseEnabled: boolean;
    presentEnabled: boolean;
    presentUnavailableReason: string | null;
    companionVisibilityLabel: string;
    companionVisibilityEnabled: boolean;
  };
  companion: {
    visible: boolean;
    displayState: DisplayState;
    isAssistantActive: boolean;
    isContinuousReviewActive: boolean;
    isQuestionDisplayed: boolean;
    isInvitationDisplayed: boolean;
    wanderingEnabled: boolean;
    nextQuestionCountdown: string | null;
  };
  invitation: { visible: boolean; snoozeMinutes: number; snoozeLabel: string } | null;
  prompt: {
    solicitationId: string;
    eventId: string | null;
    card: CardRecord;
    packageName: string | null;
    visible: boolean;
    counter: string | null;
    levelLabels: [string, string, string, string];
  } | null;
  bubblePreview: boolean;
};

export type ReviewEvent = {
  id: string;
  cardId: string;
  shownAt: string;
  answeredAt: string | null;
  outcome: string | null;
  levelBefore: number;
  levelAfter: number | null;
  dueAtBefore: string;
  dueAtAfter: string | null;
};

export type StorageError = {
  kind: "unavailable" | "corrupted" | "incompatibleVersion" | "invalid";
  message: string;
  detail: string | null;
};

export function isStorageError(value: unknown): value is StorageError {
  return typeof value === "object" && value !== null && "kind" in value && "message" in value;
}

const kindKeys: Record<StorageError["kind"], string> = {
  unavailable: "StorageErrorInaccessible",
  corrupted: "StorageErrorCorrupted",
  incompatibleVersion: "StorageErrorIncompatibleVersion",
  invalid: "StorageErrorOperationFailed",
};

/** `StorageErrorDialog.Show`: operation, error kind and diagnostic, as in v1. */
export async function showStorageError(operationKey: string, error: unknown, language: Language): Promise<void> {
  const storage = isStorageError(error) ? error : { kind: "unavailable" as const, message: String(error), detail: null };
  const body = [
    text(operationKey, language),
    text(kindKeys[storage.kind], language),
    format("StorageDiagnostic", language, storage.detail ?? storage.message),
  ].join("\n");
  await message(body, { title: text("StorageErrorTitle", language), kind: "error" });
}

export async function showMessage(
  body: string,
  title: string,
  kind: "info" | "warning" | "error" = "info",
): Promise<void> {
  await message(body, { title, kind });
}

export const api = {
  snapshot: () => invoke<Snapshot>("get_snapshot"),
  startAssistant: () => invoke<void>("start_assistant"),
  pauseAssistant: () => invoke<void>("pause_assistant"),
  presentReview: () => invoke<void>("present_review"),
  toggleCompanionVisibility: () => invoke<void>("toggle_companion_visibility"),
  companionClick: () => invoke<void>("companion_click"),
  companionHide: () => invoke<void>("companion_hide"),
  companionToggleAssistant: () => invoke<void>("companion_toggle_assistant"),
  invitationStart: () => invoke<void>("invitation_start"),
  invitationSnooze: () => invoke<void>("invitation_snooze"),
  promptAnswer: (solicitationId: string, outcome: "again" | "hard" | "good" | "easy") =>
    invoke<void>("prompt_answer", { solicitationId, outcome }),
  promptHide: (solicitationId: string) => invoke<void>("prompt_hide", { solicitationId }),
  promptAnother: (solicitationId: string) => invoke<void>("prompt_another", { solicitationId }),
  showMain: (section?: string) => invoke<void>("show_main", { section: section ?? null }),
  updateSettings: (patch: Partial<AppSettings>) => invoke<AppSettings>("update_settings", { patch }),
  saveReviewSelection: (packageIds: string[], activePackageId: string | null) =>
    invoke<AppSettings>("save_review_selection", { packageIds, activePackageId }),
  packageCards: (packageId: string) => invoke<CardRecord[]>("get_package_cards", { packageId }),
  renamePackage: (packageId: string, name: string) => invoke<boolean>("rename_package_command", { packageId, name }),
  deletePackage: (packageId: string) => invoke<boolean>("delete_package_command", { packageId }),
  createCard: (packageId: string, content: CardContentInput) =>
    invoke<string>("create_card_command", { packageId, content }),
  updateCard: (cardId: string, content: CardContentInput, reviewLevel: number | null, requirePlainActive: boolean) =>
    invoke<boolean>("update_card_command", { cardId, content, reviewLevel, requirePlainActive }),
  deleteCard: (packageId: string, cardId: string) => invoke<boolean>("delete_card_command", { packageId, cardId }),
  reviewEvents: (packageId: string | null) => invoke<ReviewEvent[]>("get_review_events_command", { packageId }),
  applicationVersion: () => invoke<string>("application_version"),
  setBubblePreview: (open: boolean) => invoke<void>("set_bubble_preview", { open }),
  promptCloseStale: (cardId: string) => invoke<void>("prompt_close_stale", { cardId }),
};
