import { useI18n } from "../i18n";
import { Modal } from "../components/Modal";
import type { DeckImportPreview } from "../transferApi";
import "./transfers.css";

/** Port of `DeckImportPreviewWindow`: the added/modified/removed summary of a deck import. */
export function DeckImportPreviewDialog({
  preview,
  onClose,
}: {
  preview: DeckImportPreview;
  onClose: (confirmed: boolean) => void;
}) {
  const { t, f } = useI18n();
  return (
    <Modal title={t("DeckImportPreviewTitle")} width={520} onClose={() => onClose(false)}>
      <form
        className="transfer-window"
        onSubmit={(event) => {
          event.preventDefault();
          onClose(true);
        }}
      >
        <h1 className="page-title">{preview.title}</h1>
        <p className="body-text semibold" style={{ marginTop: 14 }} aria-live="polite">
          {f("DeckImportCountSummary", preview.added, preview.modified, preview.removed)}
        </p>
        <div className="dialog-actions transfer-actions" style={{ marginTop: 22 }}>
          <button type="button" className="btn btn-secondary" style={{ width: 100 }} onClick={() => onClose(false)}>
            {t("Cancel")}
          </button>
          <button type="submit" className="btn btn-primary" style={{ width: 170 }} data-autofocus>
            {t("DeckImportConfirm")}
          </button>
        </div>
      </form>
    </Modal>
  );
}
