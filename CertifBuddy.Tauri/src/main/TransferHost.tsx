import { useSyncExternalStore } from "react";
import { completeTransferRequest, currentTransferRequest, subscribeTransferRequests } from "./packageTransfers";
import { DeckImportPreviewDialog } from "./DeckImportPreviewDialog";
import { ImportPreviewDialog } from "./ImportPreviewDialog";

/** Renders the import preview dialogs requested by `packageTransfers`; mount once in the main window. */
export function TransferHost() {
  const request = useSyncExternalStore(subscribeTransferRequests, currentTransferRequest);
  if (!request) return null;
  if (request.kind === "deckImport") {
    return (
      <DeckImportPreviewDialog
        preview={request.preview}
        onClose={(confirmed) => {
          completeTransferRequest();
          request.resolve(confirmed);
        }}
      />
    );
  }
  return (
    <ImportPreviewDialog
      token={request.token}
      view={request.view}
      onClose={(packageId) => {
        completeTransferRequest();
        request.resolve(packageId);
      }}
    />
  );
}
