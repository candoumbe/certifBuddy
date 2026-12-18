import { useState } from "react";
import { api, showStorageError, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Modal } from "../components/Modal";

type Row = { id: string; name: string; value: number; text: string };

/** Port of `PackageReviewFrequency.CreateEqual`. */
function equalPercentages(ids: string[]): Record<string, number> {
  const count = ids.length;
  return Object.fromEntries(ids.map((id, index) => [id, Math.floor(100 / count) + (index < 100 % count ? 1 : 0)]));
}

function parsePercentage(text: string): number | null {
  return /^[0-9]+$/.test(text) ? Number(text) : null;
}

/** Port of `PackageFrequencyWindow`, including its automatic balancing of the other rows. */
export function PackageFrequencyDialog({ snapshot, reviewIds, onClose }: { snapshot: Snapshot; reviewIds: string[]; onClose: () => void }) {
  const { t, language } = useI18n();
  const packages = snapshot.packages.map((summary) => summary.package).filter((pkg) => reviewIds.includes(pkg.id));
  const maximum = 101 - packages.length;
  const [rows, setRows] = useState<Row[]>(() => {
    const saved = snapshot.settings.reviewPackagePercentages;
    const ids = packages.map((pkg) => pkg.id);
    const valid = saved && ids.length === Object.keys(saved).length && ids.every((id) => saved[id] !== undefined);
    const percentages = valid ? saved : equalPercentages(ids);
    return packages.map((pkg) => ({ id: pkg.id, name: pkg.name, value: percentages[pkg.id], text: String(percentages[pkg.id]) }));
  });
  const [invalid, setInvalid] = useState(false);

  function change(current: Row[], index: number, value: number, text?: string): Row[] {
    let remainder = value - current[index].value;
    const next = current.map((row) => ({ ...row }));
    next[index].value = value;
    next[index].text = String(value);
    for (let other = 0; other < next.length && remainder !== 0; other++) {
      if (other === index) continue;
      const row = next[other];
      const adjustment = Math.min(Math.max(remainder, row.value - maximum), row.value - 1);
      row.value -= adjustment;
      row.text = String(row.value);
      remainder -= adjustment;
    }
    if (text !== undefined) next[index].text = text;
    setInvalid(!next.every((row) => parsePercentage(row.text) === row.value));
    return next;
  }

  function onText(index: number, text: string) {
    setRows((current) => {
      const value = parsePercentage(text);
      if (value !== null && value >= 1 && value <= maximum) return change(current, index, value, text);
      const next = current.map((row, i) => (i === index ? { ...row, text } : row));
      setInvalid(!next.every((row) => parsePercentage(row.text) === row.value));
      return next;
    });
  }

  async function save() {
    const percentages: Record<string, number> = {};
    for (const row of rows) {
      const value = parsePercentage(row.text);
      if (value === null || value < 1 || value > maximum) {
        setInvalid(true);
        return;
      }
      percentages[row.id] = value;
    }
    if (Object.values(percentages).reduce((sum, value) => sum + value, 0) !== 100) {
      setInvalid(true);
      return;
    }
    try {
      await api.updateSettings({ reviewPackagePercentages: percentages });
      onClose();
    } catch (error) {
      onClose();
      await showStorageError("PackageSelectionNotSaved", error, language);
    }
  }

  return (
    <Modal title={t("PackageFrequencies")} width={580} height={520} onClose={onClose}>
      <form
        className="frequency-window"
        onSubmit={(event) => {
          event.preventDefault();
          void save();
        }}
      >
        <p className="caption" style={{ marginBottom: 16 }}>
          {t("PackageFrequencyHelp")}
        </p>
        <div className="frequency-rows">
          {rows.map((row, index) => (
            <div key={row.id} className="frequency-row">
              <span className="body-text">{row.name}</span>
              <input className="input" aria-label={row.name} value={row.text} onChange={(event) => onText(index, event.target.value)} />
              <span className="body-text">%</span>
              <input
                className="slider"
                type="range"
                min={1}
                max={maximum}
                step={1}
                aria-label={row.name}
                value={row.value}
                style={{ ["--value" as string]: `${maximum > 1 ? ((row.value - 1) / (maximum - 1)) * 100 : 100}%` }}
                onChange={(event) => setRows((current) => change(current, index, Math.min(Math.max(Number(event.target.value), 1), maximum)))}
              />
            </div>
          ))}
        </div>
        {invalid && (
          <p className="validation-text" style={{ marginTop: 8 }}>
            {t("PackageFrequencyValidation")}
          </p>
        )}
        <div className="dialog-actions" style={{ marginTop: 16 }}>
          <button type="button" className="btn btn-secondary" onClick={onClose}>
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
