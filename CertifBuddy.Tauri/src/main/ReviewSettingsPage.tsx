import { useEffect, useRef, useState } from "react";
import { api, showStorageError, type AppSettings, type DailyReviewSlot, type Snapshot } from "../api";
import { useI18n } from "../i18n";
import { Toggle } from "./ApplicationSettingsPage";

const MAXIMUM_INTERVAL_MINUTES = Math.floor(2147483647 / 60);

type SlotInput = { id: number; time: string; questions: string };

/** `NumberStyles.None`: ASCII digits only. */
function parseDigits(value: string, max = Number.MAX_SAFE_INTEGER): number | null {
  if (!/^[0-9]+$/.test(value)) return null;
  const parsed = Number(value);
  return Number.isSafeInteger(parsed) && parsed <= max ? parsed : null;
}

/** `ReviewSettingsInput.TryParseSlot`: exact `HH:mm` and a positive question count. */
function parseSlot(input: SlotInput): DailyReviewSlot | null {
  const match = /^([01][0-9]|2[0-3]):([0-5][0-9])$/.exec(input.time);
  const questions = parseDigits(input.questions);
  if (!match || questions === null || questions < 1) return null;
  return { time: input.time, questions };
}

let nextSlotId = 1;

function slotInputs(settings: AppSettings): SlotInput[] {
  return (settings.dailyReviewSlots ?? []).map((slot) => ({
    id: nextSlotId++,
    time: slot.time.slice(0, 5),
    questions: String(slot.questions),
  }));
}

export function ReviewSettingsPage({ snapshot }: { snapshot: Snapshot }) {
  const { t, language } = useI18n();
  const settings = snapshot.settings;
  const [fixed, setFixed] = useState(settings.useFixedSchedule);
  const [questions, setQuestions] = useState(String(settings.questionsPerSeries));
  const [interval, setIntervalText] = useState(String(settings.intervalSeconds / 60));
  const [slots, setSlots] = useState<SlotInput[]>(() => slotInputs(settings));
  const [scheduleError, setScheduleError] = useState<string | null>(null);
  const [snooze, setSnooze] = useState(String(settings.reviewSnoozeMinutes));
  const [snoozeError, setSnoozeError] = useState<string | null>(null);
  const latest = useRef({ fixed, questions, interval, slots });
  latest.current = { fixed, questions, interval, slots };

  const scheduleKey = JSON.stringify([
    settings.useFixedSchedule,
    settings.questionsPerSeries,
    settings.intervalSeconds,
    settings.dailyReviewSlots,
  ]);
  useEffect(() => {
    setFixed(settings.useFixedSchedule);
    setQuestions(String(settings.questionsPerSeries));
    setIntervalText(String(settings.intervalSeconds / 60));
    setSlots(slotInputs(settings));
    setScheduleError(null);
    // Only stored schedule changes refresh the form, never the per-second snapshots.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [scheduleKey]);

  useEffect(() => {
    setSnooze(String(settings.reviewSnoozeMinutes));
  }, [settings.reviewSnoozeMinutes]);

  async function persist(patch: Partial<AppSettings>) {
    try {
      await api.updateSettings(patch);
      return true;
    } catch (error) {
      await showStorageError("PreferencesFailure", error, language);
      return false;
    }
  }

  /** `SaveReviewSettings`. */
  async function saveReviewSettings(state = latest.current) {
    const parsedSlots: DailyReviewSlot[] = [];
    if (state.fixed) {
      for (const input of state.slots) {
        const slot = parseSlot(input);
        if (!slot || parsedSlots.some((existing) => existing.time === slot.time)) {
          setScheduleError(t("InvalidDailySchedule"));
          return;
        }
        parsedSlots.push(slot);
      }
      if (parsedSlots.length === 0) {
        setScheduleError(t("InvalidDailySchedule"));
        return;
      }
    }
    let questionsPerSeries = settings.questionsPerSeries;
    let intervalSeconds = settings.intervalSeconds;
    if (!state.fixed) {
      const parsedQuestions = parseDigits(state.questions);
      const parsedInterval = parseDigits(state.interval, 2147483647);
      if (
        parsedQuestions === null ||
        parsedQuestions < 1 ||
        parsedInterval === null ||
        parsedInterval < 1 ||
        parsedInterval > MAXIMUM_INTERVAL_MINUTES
      ) {
        setScheduleError(t("InvalidReviewSettingsMessage"));
        return;
      }
      questionsPerSeries = parsedQuestions;
      intervalSeconds = parsedInterval * 60;
    }
    const dailyReviewSlots = state.fixed ? [...parsedSlots].sort((a, b) => a.time.localeCompare(b.time)) : settings.dailyReviewSlots;
    const unchanged =
      intervalSeconds === settings.intervalSeconds &&
      questionsPerSeries === settings.questionsPerSeries &&
      state.fixed === settings.useFixedSchedule &&
      JSON.stringify((dailyReviewSlots ?? []).map((slot) => [slot.time.slice(0, 5), slot.questions])) ===
        JSON.stringify((settings.dailyReviewSlots ?? []).map((slot) => [slot.time.slice(0, 5), slot.questions]));
    if (!unchanged && !(await persist({ intervalSeconds, questionsPerSeries, useFixedSchedule: state.fixed, dailyReviewSlots }))) {
      return;
    }
    setScheduleError(null);
  }

  function setMode(nextFixed: boolean) {
    setFixed(nextFixed);
    void saveReviewSettings({ ...latest.current, fixed: nextFixed });
  }

  function addSlot() {
    const next = [...slots, { id: nextSlotId++, time: "09:00", questions: "1" }];
    setSlots(next);
    void saveReviewSettings({ ...latest.current, slots: next });
  }

  function removeSlot(id: number) {
    const next = slots.filter((slot) => slot.id !== id);
    setSlots(next);
    void saveReviewSettings({ ...latest.current, slots: next });
  }

  async function saveSnooze() {
    const minutes = parseDigits(snooze, 2147483647);
    if (minutes === null || minutes < 1 || minutes > 120) {
      setSnoozeError(t("InvalidReviewSnoozeMinutes"));
      return;
    }
    if (minutes === settings.reviewSnoozeMinutes || (await persist({ reviewSnoozeMinutes: minutes }))) {
      setSnoozeError(null);
    }
  }

  return (
    <div className="page">
      <div className="page-body">
        <h1 className="page-title">{t("SettingsReviewsTitle")}</h1>
        <p className="page-subtitle page-subtitle-gap">{t("SettingsReviewsSubtitle")}</p>
        <p className="page-subtitle" style={{ marginTop: 10 }}>
          {t("SettingsAutoSaveHelp")}
        </p>

        <section className="card" style={{ marginTop: 24 }}>
          <h2 className="section-heading">{t("ReviewScheduleHeading")}</h2>
          <div className="row" style={{ marginTop: 14 }}>
            <label className="radio" style={{ marginRight: 20 }}>
              <input type="radio" name="schedule-mode" checked={!fixed} onChange={() => setMode(false)} />
              {t("IntervalMode")}
            </label>
            <label className="radio">
              <input type="radio" name="schedule-mode" checked={fixed} onChange={() => setMode(true)} />
              {t("FixedScheduleMode")}
            </label>
          </div>
          {!fixed ? (
            <div>
              <div className="row" style={{ marginTop: 12, gap: 16 }}>
                <div className="field">
                  <label className="field-label" htmlFor="questions-per-series">
                    {t("QuestionsPerSeries")}
                  </label>
                  <input
                    id="questions-per-series"
                    className="input"
                    style={{ width: 128 }}
                    value={questions}
                    title={t("QuestionsPerSeriesTooltip")}
                    onChange={(event) => setQuestions(event.target.value)}
                    onBlur={() => void saveReviewSettings()}
                  />
                </div>
                <div className="field">
                  <label className="field-label" htmlFor="interval-minutes">
                    {t("AssistantInterval")}
                  </label>
                  <input
                    id="interval-minutes"
                    className="input"
                    style={{ width: 72 }}
                    value={interval}
                    title={t("IntervalTooltip")}
                    onChange={(event) => setIntervalText(event.target.value)}
                    onBlur={() => void saveReviewSettings()}
                  />
                </div>
              </div>
              <p className="caption" style={{ marginTop: 8 }}>
                {t("ReviewIntervalStartHelp")}
              </p>
            </div>
          ) : (
            <div style={{ marginTop: 12 }}>
              <p className="caption">{t("DailyScheduleHelp")}</p>
              <div style={{ marginTop: 8 }}>
                {slots.map((slot) => (
                  <div className="row" key={slot.id} style={{ marginBottom: 8, alignItems: "flex-end" }}>
                    <div className="field" style={{ marginRight: 16 }}>
                      <span className="field-label">{t("ScheduleTime")}</span>
                      <input
                        className="input"
                        style={{ width: 88 }}
                        value={slot.time}
                        title={t("ScheduleTime")}
                        aria-label={t("ScheduleTime")}
                        onChange={(event) =>
                          setSlots((current) => current.map((item) => (item.id === slot.id ? { ...item, time: event.target.value } : item)))
                        }
                        onBlur={() => void saveReviewSettings()}
                      />
                    </div>
                    <div className="field" style={{ marginRight: 16 }}>
                      <span className="field-label">{t("QuestionsPerSeries")}</span>
                      <input
                        className="input"
                        style={{ width: 128 }}
                        value={slot.questions}
                        title={t("QuestionsPerSeriesTooltip")}
                        aria-label={t("QuestionsPerSeries")}
                        onChange={(event) =>
                          setSlots((current) =>
                            current.map((item) => (item.id === slot.id ? { ...item, questions: event.target.value } : item)),
                          )
                        }
                        onBlur={() => void saveReviewSettings()}
                      />
                    </div>
                    <button className="btn btn-secondary" onClick={() => removeSlot(slot.id)}>
                      {t("RemoveScheduleSlot")}
                    </button>
                  </div>
                ))}
              </div>
              <button className="btn btn-secondary" onClick={addSlot}>
                {t("AddScheduleSlot")}
              </button>
            </div>
          )}
          {scheduleError && (
            <p className="validation-text" style={{ marginTop: 12 }} aria-live="polite">
              {scheduleError}
            </p>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("ManualReviewModeHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("ManualReviewModeDescription")}
          </p>
          <div className="row" style={{ marginTop: 12 }}>
            {(
              [
                ["oneQuestion", "ManualReviewOneQuestion"],
                ["series", "ManualReviewOneSeries"],
                ["infinite", "ManualReviewInfinite"],
              ] as const
            ).map(([mode, key], index) => (
              <label className="radio" key={mode} style={index < 2 ? { marginRight: 20 } : undefined}>
                <input
                  type="radio"
                  name="manual-review-mode"
                  checked={settings.clickReviewMode === mode}
                  onChange={() => void persist({ clickReviewMode: mode })}
                />
                {t(key)}
              </label>
            ))}
          </div>
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("ReviewInvitationsHeading")}</h2>
          <p className="caption" style={{ marginTop: 6 }}>
            {t("ReviewInvitationsDescription")}
          </p>
          <div className="field" style={{ marginTop: 12 }}>
            <label className="field-label" htmlFor="snooze-minutes">
              {t("ReviewSnoozeMinutes")}
            </label>
            <input
              id="snooze-minutes"
              className="input"
              style={{ width: 72 }}
              value={snooze}
              title={t("ReviewSnoozeMinutesTooltip")}
              onChange={(event) => setSnooze(event.target.value)}
              onBlur={() => void saveSnooze()}
            />
          </div>
          {snoozeError && (
            <p className="validation-text" style={{ marginTop: 8 }} aria-live="polite">
              {snoozeError}
            </p>
          )}
        </section>

        <section className="card" style={{ marginTop: 16 }}>
          <h2 className="section-heading">{t("ReviewInterruptionsHeading")}</h2>
          <div style={{ marginTop: 12 }}>
            <Toggle
              checked={settings.pauseDuringTeamsMeetings}
              label={t("PauseDuringTeamsMeetings")}
              onChange={(value) => void persist({ pauseDuringTeamsMeetings: value })}
            />
          </div>
          <p className="caption" style={{ marginTop: 8 }}>
            {t("TeamsMeetingHelp")}
          </p>
          {snapshot.home.teamsFailureVisible && (
            <p className="secondary-text" style={{ marginTop: 12 }} aria-live="polite">
              {t("TeamsDetectionFailure")}
            </p>
          )}
          <p className="caption" style={{ marginTop: 16 }}>
            {t("SystemInterruptionInfo")}
          </p>
        </section>
      </div>
    </div>
  );
}
