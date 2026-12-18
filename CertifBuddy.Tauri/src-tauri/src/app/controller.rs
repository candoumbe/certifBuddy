use std::collections::HashSet;

use chrono::{DateTime, Duration, Utc};
use serde::Serialize;

use crate::core::assistant::AssistantSession;
use crate::core::schedule::Slot;
use crate::core::text::{format, text};
use crate::review_scheduler::{ReviewOutcome, calculate_next_level};
use crate::storage::cards::{CardRecord, get_cards};
use crate::storage::database::{LocalDatabase, StorageError, StorageErrorKind, StorageResult};
use crate::storage::packages::{PackageSummary, get_package_summaries};
use crate::storage::reviews::{
    ReviewEvent, complete_review, get_next_review_card_id, start_review,
};
use crate::storage::settings::{AppSettings, ManualReviewMode, get_settings};

/// Port of `CompanionDisplayStateMachine`.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Default)]
#[serde(rename_all = "camelCase")]
pub enum DisplayState {
    #[default]
    Visible,
    Hidden,
    Invitation,
    Question,
    Paused,
}

#[derive(Debug, Default)]
pub struct DisplayStateMachine {
    pub state: DisplayState,
    pub is_hidden: bool,
    pub is_paused: bool,
    pub is_question_displayed: bool,
    pub is_invitation_displayed: bool,
}

impl DisplayStateMachine {
    pub fn try_hide(&mut self) -> bool {
        if self.is_hidden {
            return false;
        }
        self.is_hidden = true;
        self.is_invitation_displayed = false;
        self.update();
        true
    }

    pub fn show(&mut self) {
        self.is_hidden = false;
        self.is_invitation_displayed = false;
        self.update();
    }

    pub fn try_show_invitation(&mut self) -> bool {
        if self.is_paused || self.is_question_displayed {
            return false;
        }
        if !self.is_invitation_displayed {
            self.is_hidden = false;
            self.is_invitation_displayed = true;
            self.update();
        }
        true
    }

    pub fn dismiss_invitation(&mut self) {
        if self.is_invitation_displayed {
            self.is_invitation_displayed = false;
            self.update();
        }
    }

    pub fn begin_question(&mut self) {
        self.is_hidden = false;
        self.is_invitation_displayed = false;
        self.is_question_displayed = true;
        self.update();
    }

    pub fn complete_question(&mut self) {
        if self.is_question_displayed {
            self.is_question_displayed = false;
            self.update();
        }
    }

    pub fn set_paused(&mut self, paused: bool) {
        self.is_paused = paused;
        if paused {
            self.is_invitation_displayed = false;
        }
        self.update();
    }

    fn update(&mut self) {
        self.state = if self.is_hidden {
            DisplayState::Hidden
        } else if self.is_question_displayed {
            DisplayState::Question
        } else if self.is_invitation_displayed {
            DisplayState::Invitation
        } else if self.is_paused {
            DisplayState::Paused
        } else {
            DisplayState::Visible
        };
    }
}

#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub enum NoticeKind {
    Information,
    Warning,
    Error,
}

/// A message box shown by the runtime, as v1 `MessageBox.Show` calls.
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Notice {
    pub kind: NoticeKind,
    pub title: String,
    pub message: String,
}

#[derive(Debug, Clone, Copy)]
pub struct MotionFlags {
    pub visible: bool,
    pub assistant_active: bool,
    pub question_displayed: bool,
    pub wandering_enabled: bool,
}

/// Character animation events consumed by the companion (`CompanionCharacterStateMachine`).
#[derive(Debug, Clone, PartialEq, Eq, Serialize)]
#[serde(rename_all = "camelCase", tag = "type")]
pub enum CharacterEvent {
    BeginQuestion {
        solicitation_id: String,
    },
    CompleteSolicitation {
        solicitation_id: String,
        outcome: Option<String>,
    },
}

#[derive(Debug, Clone)]
struct Prompt {
    solicitation_id: String,
    card: CardRecord,
    package_name: Option<String>,
    event: Option<ReviewEvent>,
    visible: bool,
    finalized: bool,
    recorded_outcome: Option<ReviewOutcome>,
    storage_failure: bool,
    counter: Option<(i64, Option<i64>)>,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct PromptView {
    pub solicitation_id: String,
    pub event_id: Option<String>,
    pub card: CardRecord,
    pub package_name: Option<String>,
    pub visible: bool,
    pub counter: Option<String>,
    pub level_labels: [String; 4],
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct HomeView {
    pub assistant_status: String,
    pub active_package_status: String,
    pub next_series_status: String,
    pub review_summary: String,
    pub teams_failure_visible: bool,
    pub package_hint_visible: bool,
    pub start_enabled: bool,
    pub pause_enabled: bool,
    pub present_enabled: bool,
    pub present_unavailable_reason: Option<String>,
    pub companion_visibility_label: String,
    pub companion_visibility_enabled: bool,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CompanionView {
    pub visible: bool,
    pub display_state: DisplayState,
    pub is_assistant_active: bool,
    pub is_continuous_review_active: bool,
    pub is_question_displayed: bool,
    pub is_invitation_displayed: bool,
    pub wandering_enabled: bool,
    pub next_question_countdown: Option<String>,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct InvitationView {
    pub visible: bool,
    pub snooze_minutes: i64,
    pub snooze_label: String,
}

#[derive(Debug, Clone, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Snapshot {
    pub language: String,
    pub theme: String,
    pub avatar_preset_id: String,
    pub avatar_size_percent: i32,
    pub bubble_size_percent: i32,
    pub settings: AppSettings,
    pub packages: Vec<PackageSummary>,
    pub home: HomeView,
    pub companion: CompanionView,
    pub invitation: Option<InvitationView>,
    pub prompt: Option<PromptView>,
    /// `_bubblePreviewWindow` is open (sample question bubble used to judge the bubble size).
    pub bubble_preview: bool,
}

fn outcome_name(outcome: ReviewOutcome) -> &'static str {
    crate::storage::reviews::outcome_to_database(outcome)
}

/// `FormatCountdown`: `HH:mm:ss`, rounded up to the second.
pub fn format_countdown(remaining: Duration) -> String {
    let milliseconds = remaining.num_milliseconds().max(0);
    let total = (milliseconds + 999) / 1000;
    format!(
        "{:02}:{:02}:{:02}",
        total / 3600,
        total / 60 % 60,
        total % 60
    )
}

fn storage_kind_key(error: &StorageError) -> &'static str {
    match error.kind {
        StorageErrorKind::Corrupted => "StorageErrorCorrupted",
        StorageErrorKind::IncompatibleVersion => "StorageErrorIncompatibleVersion",
        StorageErrorKind::Unavailable => "StorageErrorInaccessible",
        StorageErrorKind::Invalid => "StorageErrorOperationFailed",
    }
}

/// `LocalStorageErrorText.Format`.
pub fn storage_error_message(operation_key: &str, error: &StorageError, language: &str) -> String {
    let diagnostic = error
        .detail
        .clone()
        .unwrap_or_else(|| error.message.clone());
    [
        text(operation_key, language),
        text(storage_kind_key(error), language),
        format("StorageDiagnostic", language, &[&diagnostic]),
    ]
    .join("\n")
}

/// Orchestrates reviews exactly like the v1 `MainWindow` partial classes.
pub struct Controller {
    pub database: LocalDatabase,
    session: AssistantSession,
    pub settings: AppSettings,
    pub packages: Vec<PackageSummary>,
    display: DisplayStateMachine,
    presented_card_ids: HashSet<String>,
    last_review_card_id: Option<String>,
    prompt: Option<Prompt>,
    invitation_window_open: bool,
    invitation_visible: bool,
    invitation_snoozed_until: Option<DateTime<Utc>>,
    pub teams_meeting_active: bool,
    pub has_checked_teams_meeting: bool,
    pub teams_detection_failed: bool,
    pub system_locked: bool,
    pub system_suspended: bool,
    is_closed: bool,
    pub notices: Vec<Notice>,
    pub character_events: Vec<CharacterEvent>,
    pub companion_started: bool,
    pub statistics_dirty: bool,
    pub bubble_preview: bool,
}

impl Controller {
    pub fn new(database: LocalDatabase) -> StorageResult<Self> {
        let connection = database.open()?;
        crate::storage::reviews::recover_open_reviews(&connection, Utc::now())?;
        let settings = get_settings(&connection)?;
        let packages = get_package_summaries(&connection)?;
        drop(connection);
        let session = AssistantSession::new(
            settings.assistant_enabled,
            Duration::seconds(settings.interval_seconds),
            settings.questions_per_series,
            settings.use_fixed_schedule,
            &slots(&settings),
        )
        .map_err(StorageError::invalid)?;
        let mut controller = Self {
            database,
            session,
            settings,
            packages,
            display: DisplayStateMachine::default(),
            presented_card_ids: HashSet::new(),
            last_review_card_id: None,
            prompt: None,
            invitation_window_open: false,
            invitation_visible: false,
            invitation_snoozed_until: None,
            teams_meeting_active: false,
            has_checked_teams_meeting: false,
            teams_detection_failed: false,
            system_locked: false,
            system_suspended: false,
            is_closed: false,
            notices: Vec::new(),
            character_events: Vec::new(),
            companion_started: false,
            statistics_dirty: false,
            bubble_preview: false,
        };
        let paused = !controller.session.is_active();
        controller.display.set_paused(paused);
        Ok(controller)
    }

    fn language(&self) -> &str {
        &self.settings.ui_language
    }

    fn t(&self, key: &str) -> String {
        crate::core::text::avatar_text(key, self.language(), &self.settings.avatar_preset_id)
    }

    fn notice(&mut self, kind: NoticeKind, title_key: &str, message: String) {
        let title = self.t(title_key);
        self.notices.push(Notice {
            kind,
            title,
            message,
        });
    }

    fn storage_notice(&mut self, operation_key: &str, error: &StorageError) {
        let message = storage_error_message(operation_key, error, self.language());
        self.notice(NoticeKind::Error, "StorageErrorTitle", message);
    }

    fn pause_teams_detection_pending(&self) -> bool {
        self.settings.pause_during_teams_meetings && !self.has_checked_teams_meeting
    }

    /// `SelectedReviewPackages`: configured ids that exist and have active cards, in list order.
    pub fn selected_review_packages(&self) -> Vec<PackageSummary> {
        let ids = self.settings.effective_review_package_ids();
        self.packages
            .iter()
            .filter(|summary| ids.contains(&summary.package.id) && summary.card_count > 0)
            .cloned()
            .collect()
    }

    pub fn reload(&mut self) -> StorageResult<()> {
        let connection = self.database.open()?;
        let settings = get_settings(&connection)?;
        self.packages = get_package_summaries(&connection)?;
        self.apply_settings(settings);
        Ok(())
    }

    /// Applies saved settings to the running session (`SaveReviewSettings` and preference handlers).
    pub fn apply_settings(&mut self, settings: AppSettings) {
        let _ = self
            .session
            .set_interval(Duration::seconds(settings.interval_seconds));
        let _ = self
            .session
            .set_questions_per_series(settings.questions_per_series);
        let _ = self
            .session
            .set_schedule(settings.use_fixed_schedule, &slots(&settings));
        let pause_was_enabled = self.settings.pause_during_teams_meetings;
        self.settings = settings;
        // `PauseDuringTeamsMeetings_Changed`.
        match (pause_was_enabled, self.settings.pause_during_teams_meetings) {
            (true, false) => {
                self.teams_detection_failed = false;
                self.set_teams_meeting(false, false);
            }
            (false, true) => crate::platform::teams::request_refresh(),
            _ => {}
        }
    }

    // ---------- Assistant ----------

    pub fn start_assistant(&mut self) {
        if self.teams_meeting_active || self.pause_teams_detection_pending() {
            return;
        }
        self.update_assistant_state(true);
        if self.session.is_active() {
            self.present_next_review_card(true, false, false, false, false);
        }
    }

    pub fn pause_assistant(&mut self) {
        self.update_assistant_state(false);
    }

    fn update_assistant_state(&mut self, is_active: bool) {
        let result = (|| -> StorageResult<bool> {
            let connection = self.database.open()?;
            let mut settings = get_settings(&connection)?;
            if is_active && self.selected_review_packages().is_empty() {
                return Ok(false);
            }
            settings.assistant_enabled = is_active;
            crate::storage::settings::save_settings(&connection, &settings)?;
            self.settings = settings;
            Ok(true)
        })();
        match result {
            Ok(false) => {
                let message = self.t("SelectPackageForReview");
                self.notice(NoticeKind::Warning, "ActivationFailed", message);
            }
            Ok(true) => {
                if is_active {
                    self.session.start_immediately();
                } else {
                    self.session.pause();
                    self.presented_card_ids.clear();
                    self.close_prompt_if_open();
                }
            }
            Err(error) => self.storage_notice("AssistantSettingsFailure", &error),
        }
        self.refresh_display_pause();
    }

    pub fn present_review(&mut self) {
        self.present_manual_review(false);
    }

    fn present_manual_review(&mut self, companion_click: bool) {
        let mode = self.settings.click_review_mode;
        if companion_click && !self.session.is_active() {
            self.present_next_review_card(
                true,
                mode != ManualReviewMode::Infinite,
                false,
                mode == ManualReviewMode::Infinite,
                true,
            );
            return;
        }
        self.present_next_review_card(
            true,
            mode == ManualReviewMode::OneQuestion,
            mode == ManualReviewMode::Series,
            mode == ManualReviewMode::Infinite,
            false,
        );
    }

    /// Timer tick (`ReviewTimer_Tick`), every second.
    pub fn tick(&mut self) {
        if self.pause_teams_detection_pending() || self.system_locked {
            return;
        }
        self.refresh_display_pause();
        if self.session.is_continuous_review_active() {
            self.dismiss_scheduled_review_invitation();
            if self.display.is_hidden {
                self.display.show();
            }
            if self.session.can_present() {
                self.present_next_review_card(false, false, false, false, false);
            }
            return;
        }
        self.refresh_scheduled_review_invitation();
    }

    pub fn set_system_locked(&mut self, locked: bool) {
        self.system_locked = locked;
        self.update_system_availability();
    }

    pub fn set_system_suspended(&mut self, suspended: bool) {
        self.system_suspended = suspended;
        self.update_system_availability();
    }

    /// `ApplyTeamsMeetingState`.
    pub fn set_teams_meeting(&mut self, active: bool, failed: bool) {
        self.has_checked_teams_meeting = true;
        self.teams_detection_failed = failed;
        let active = active && self.settings.pause_during_teams_meetings;
        if self.teams_meeting_active == active {
            return;
        }
        self.teams_meeting_active = active;
        if active {
            self.display.try_hide();
        } else {
            self.display.show();
        }
        self.update_system_availability();
    }

    fn update_system_availability(&mut self) {
        if self.system_suspended || self.teams_meeting_active {
            self.session.suspend();
            self.presented_card_ids.clear();
            self.close_prompt_if_open();
        } else {
            self.session.resume();
        }
        if self.system_locked {
            self.dismiss_scheduled_review_invitation();
        }
        self.refresh_display_pause();
    }

    fn refresh_display_pause(&mut self) {
        let paused = !self.session.is_active();
        if self.display.is_paused != paused {
            self.display.set_paused(paused);
            if paused {
                self.invitation_window_open = false;
                self.invitation_visible = false;
            }
        }
    }

    // ---------- Presentation ----------

    fn next_review_card_id(
        &mut self,
        package_ids: &[String],
        last_card_id: Option<&str>,
    ) -> StorageResult<Option<String>> {
        let connection = self.database.open()?;
        let excluded = if self.session.is_continuous_review_active() {
            self.presented_card_ids.clone()
        } else {
            HashSet::new()
        };
        let percentages = self.settings.review_package_percentages.clone();
        let card = get_next_review_card_id(
            &connection,
            package_ids,
            percentages.as_ref(),
            last_card_id,
            &excluded,
            rand_sample(),
        )?;
        if card.is_some()
            || !self.session.is_manual_infinite_review()
            || self.presented_card_ids.is_empty()
        {
            return Ok(card);
        }
        self.presented_card_ids.clear();
        get_next_review_card_id(
            &connection,
            package_ids,
            percentages.as_ref(),
            last_card_id,
            &HashSet::new(),
            rand_sample(),
        )
    }

    fn find_card(
        &self,
        packages: &[PackageSummary],
        card_id: &str,
    ) -> StorageResult<Option<(CardRecord, String)>> {
        let connection = self.database.open()?;
        for package in packages {
            if let Some(card) = get_cards(&connection, &package.package.id, true)?
                .into_iter()
                .find(|card| card.id == card_id)
            {
                return Ok(Some((card, package.package.name.clone())));
            }
        }
        Ok(None)
    }

    fn present_next_review_card(
        &mut self,
        show_no_card_message: bool,
        manual: bool,
        manual_series: bool,
        manual_infinite: bool,
        allow_while_paused: bool,
    ) {
        let can_present = if allow_while_paused {
            self.session.can_present_once_while_paused()
        } else if manual || manual_series || manual_infinite {
            self.session.can_present_manually()
        } else {
            self.session.can_present()
        };
        if self.is_closed
            || self.system_locked
            || self.system_suspended
            || self.teams_meeting_active
            || self.pause_teams_detection_pending()
            || !can_present
        {
            return;
        }
        let result = (|| -> StorageResult<()> {
            let packages = self.selected_review_packages();
            if packages.is_empty() {
                if show_no_card_message {
                    let message = self.t("SelectPackageForReview");
                    self.notice(NoticeKind::Information, "NoCardsAvailable", message);
                }
                return Ok(());
            }
            let ids: Vec<String> = packages
                .iter()
                .map(|package| package.package.id.clone())
                .collect();
            let last = self.last_review_card_id.clone();
            let Some(card_id) = self.next_review_card_id(&ids, last.as_deref())? else {
                if self.session.is_continuous_review_active() {
                    self.session.end_series();
                    self.presented_card_ids.clear();
                }
                if show_no_card_message {
                    let message = self.t("NoCardDue");
                    self.notice(NoticeKind::Information, "ReviewCompleted", message);
                }
                return Ok(());
            };
            let (card, package_name) =
                self.find_card(&packages, &card_id)?
                    .ok_or_else(|| StorageError {
                        kind: StorageErrorKind::Invalid,
                        message: self.t("ReviewCardMissing"),
                        detail: Some(format!("Carte introuvable : {card_id}.")),
                    })?;
            let can_begin = if allow_while_paused {
                if manual_infinite {
                    self.session.try_begin_paused_manual_infinite_review(true)
                } else {
                    self.session.try_begin_paused_manual_presentation(true)
                }
            } else if manual_infinite && !self.session.is_manual_infinite_review() {
                self.session.try_begin_manual_infinite_review(true)
            } else if manual_series {
                self.session.try_begin_manual_series_presentation(true)
            } else if manual {
                self.session.try_begin_manual_presentation(true)
            } else {
                self.session.try_begin_presentation(true)
            };
            if !can_begin {
                return Ok(());
            }
            if !manual
                || manual_series
                || manual_infinite
                || self.session.is_manual_infinite_review()
            {
                if self.session.questions_presented_in_series() == 0 {
                    self.presented_card_ids.clear();
                }
                self.presented_card_ids.insert(card.id.clone());
            }
            let package_name = (packages.len() > 1).then_some(package_name);
            self.show_review_bubble(card, package_name);
            Ok(())
        })();
        if let Err(error) = result {
            self.session.pause();
            self.presented_card_ids.clear();
            self.storage_notice("ReviewPromptNotSaved", &error);
        }
        self.refresh_display_pause();
    }

    fn show_review_bubble(&mut self, card: CardRecord, package_name: Option<String>) {
        let solicitation_id = uuid::Uuid::new_v4().simple().to_string();
        let counter = self.session.is_continuous_review_active().then(|| {
            (
                self.session.questions_presented_in_series() + 1,
                (!self.session.is_manual_infinite_review()).then(|| self.session.series_target()),
            )
        });
        let mut prompt = Prompt {
            solicitation_id: solicitation_id.clone(),
            card,
            package_name,
            event: None,
            visible: true,
            finalized: false,
            recorded_outcome: None,
            storage_failure: false,
            counter,
        };
        self.character_events
            .push(CharacterEvent::BeginQuestion { solicitation_id });
        self.display.begin_question();
        self.invitation_window_open = false;
        self.invitation_visible = false;
        let started = self
            .database
            .open()
            .and_then(|mut connection| start_review(&mut connection, &prompt.card.id, Utc::now()));
        match started {
            Ok(event) => {
                prompt.event = Some(event);
                self.prompt = Some(prompt);
            }
            Err(error) => {
                prompt.storage_failure = true;
                self.prompt = Some(prompt);
                self.storage_notice("ReviewPromptNotSaved", &error);
                self.close_prompt_if_open();
            }
        }
    }

    fn finalize_prompt(&mut self, outcome: ReviewOutcome) -> bool {
        let Some(prompt) = self.prompt.as_mut() else {
            return false;
        };
        let Some(event) = prompt.event.clone() else {
            return false;
        };
        if prompt.finalized {
            return false;
        }
        let result = self.database.open().and_then(|mut connection| {
            complete_review(&mut connection, &event.id, Utc::now(), outcome)
        });
        match result {
            Ok(_) => {
                let prompt = self.prompt.as_mut().expect("prompt exists");
                prompt.finalized = true;
                prompt.recorded_outcome = Some(outcome);
                self.statistics_dirty = true;
                true
            }
            Err(error) => {
                self.prompt.as_mut().expect("prompt exists").storage_failure = true;
                self.storage_notice("ReviewResultNotSaved", &error);
                false
            }
        }
    }

    /// Self-assessment buttons (`FinalizeAndClose`).
    pub fn prompt_answer(&mut self, solicitation_id: &str, outcome: ReviewOutcome) {
        if !self.is_current_prompt(solicitation_id) {
            return;
        }
        if self.finalize_prompt(outcome) {
            self.close_prompt();
        }
    }

    /// Close button: hides the prompt (`HideRequested`).
    pub fn prompt_hide(&mut self, solicitation_id: &str) {
        if !self.is_current_prompt(solicitation_id) {
            return;
        }
        if self.session.is_manual_infinite_review() {
            self.session.end_series();
            self.presented_card_ids.clear();
            if let Some(prompt) = self.prompt.as_mut() {
                prompt.counter = Some((1, None));
            }
        } else if self.session.is_series_active() && self.session.series_target() > 1 {
            self.close_prompt_if_open();
            return;
        }
        if let Some(prompt) = self.prompt.as_mut() {
            prompt.visible = false;
        }
    }

    fn toggle_prompt_visibility(&mut self) {
        let Some(prompt) = self.prompt.as_ref() else {
            return;
        };
        if prompt.visible {
            let id = prompt.solicitation_id.clone();
            self.prompt_hide(&id);
            return;
        }
        if self.system_locked
            || self.system_suspended
            || self.teams_meeting_active
            || self.is_closed
        {
            return;
        }
        if let Some(prompt) = self.prompt.as_mut() {
            prompt.visible = true;
        }
    }

    /// "Une autre" (`ReviewBubble_AnotherQuestionRequested`).
    pub fn prompt_another(&mut self, solicitation_id: &str) {
        if !self.is_current_prompt(solicitation_id)
            || (!self.session.is_active() && !self.session.is_manual_presentation_in_progress())
            || self.system_locked
            || self.system_suspended
            || self.teams_meeting_active
            || self.is_closed
        {
            return;
        }
        let result = (|| -> StorageResult<()> {
            let packages = self.selected_review_packages();
            let current = self.prompt.as_ref().expect("prompt exists").card.id.clone();
            let ids: Vec<String> = packages
                .iter()
                .map(|package| package.package.id.clone())
                .collect();
            let mut excluded = self.presented_card_ids.clone();
            excluded.insert(current.clone());
            let connection = self.database.open()?;
            let percentages = self.settings.review_package_percentages.clone();
            let mut next = get_next_review_card_id(
                &connection,
                &ids,
                percentages.as_ref(),
                Some(&current),
                &excluded,
                rand_sample(),
            )?;
            let mut wrapped = false;
            if next.is_none() && self.session.is_manual_infinite_review() {
                wrapped = true;
                next = get_next_review_card_id(
                    &connection,
                    &ids,
                    percentages.as_ref(),
                    Some(&current),
                    &HashSet::from([current.clone()]),
                    rand_sample(),
                )?;
            }
            drop(connection);
            let Some(next_id) = next else {
                let message = self.t("NoOtherQuestion");
                self.notice(NoticeKind::Information, "NoCardsAvailable", message);
                return Ok(());
            };
            let (card, package_name) =
                self.find_card(&packages, &next_id)?
                    .ok_or_else(|| StorageError {
                        kind: StorageErrorKind::Invalid,
                        message: self.t("ReviewCardMissing"),
                        detail: Some(format!("Carte introuvable : {next_id}.")),
                    })?;
            // ReplaceCard: the replaced question is recorded as passed.
            if !self.finalize_prompt(ReviewOutcome::Passed) {
                return Ok(());
            }
            let event = {
                let mut connection = self.database.open()?;
                start_review(&mut connection, &card.id, Utc::now())
            };
            let prompt = self.prompt.as_mut().expect("prompt exists");
            prompt.card = card;
            prompt.package_name = (packages.len() > 1).then_some(package_name);
            prompt.finalized = false;
            prompt.recorded_outcome = None;
            match event {
                Ok(event) => prompt.event = Some(event),
                Err(error) => {
                    prompt.event = None;
                    prompt.storage_failure = true;
                    self.storage_notice("ReviewPromptNotSaved", &error);
                    self.close_prompt_if_open();
                    return Ok(());
                }
            }
            self.last_review_card_id = Some(current.clone());
            if wrapped {
                self.presented_card_ids.clear();
            }
            self.presented_card_ids.insert(current);
            self.presented_card_ids.insert(next_id);
            Ok(())
        })();
        if let Err(error) = result {
            self.storage_notice("ReviewPromptNotSaved", &error);
        }
    }

    fn is_current_prompt(&self, solicitation_id: &str) -> bool {
        self.prompt
            .as_ref()
            .is_some_and(|prompt| prompt.solicitation_id == solicitation_id)
    }

    /// Pauses the session without saving settings (selection or deletion made it unusable).
    pub fn pause_session(&mut self) {
        self.session.pause();
        self.presented_card_ids.clear();
        self.close_prompt_if_open();
        self.refresh_display_pause();
    }

    pub fn prompt_card_id(&self) -> Option<String> {
        self.prompt.as_ref().map(|prompt| prompt.card.id.clone())
    }

    /// Replaces the displayed card after an edit in the prompt.
    pub fn refresh_prompt_card(&mut self, card: CardRecord) {
        if let Some(prompt) = self.prompt.as_mut() {
            if prompt.card.id == card.id {
                prompt.card = card;
            }
        }
    }

    /// Closes the prompt permanently, recording "no result" when unanswered (`CloseIfOpen`).
    pub fn close_prompt_if_open(&mut self) {
        if self.prompt.is_none() {
            return;
        }
        let needs_finalize = self
            .prompt
            .as_ref()
            .is_some_and(|prompt| prompt.event.is_some() && !prompt.finalized);
        if needs_finalize {
            self.finalize_prompt(ReviewOutcome::NoResult);
        }
        self.close_prompt();
    }

    /// `CloseAfterCardDeletion`: the deleted card's events are gone, so nothing is recorded.
    pub fn close_prompt_after_card_deletion(&mut self, card_id: &str) {
        let Some(prompt) = self.prompt.as_mut() else {
            return;
        };
        if prompt.card.id != card_id {
            return;
        }
        prompt.finalized = true;
        self.close_prompt();
    }

    /// `ReviewBubble_Closed`.
    fn close_prompt(&mut self) {
        let Some(prompt) = self.prompt.take() else {
            return;
        };
        let mut has_more = false;
        if !self.is_closed
            && !prompt.storage_failure
            && prompt
                .recorded_outcome
                .is_some_and(|outcome| outcome != ReviewOutcome::NoResult)
            && self.session.is_continuous_review_active()
            && !self.session.will_end_series_after_current_presentation()
        {
            let ids: Vec<String> = self
                .selected_review_packages()
                .iter()
                .map(|package| package.package.id.clone())
                .collect();
            match self.next_review_card_id(&ids, Some(&prompt.card.id)) {
                Ok(card) => has_more = !ids.is_empty() && card.is_some(),
                Err(error) => {
                    self.session.pause();
                    self.presented_card_ids.clear();
                    self.storage_notice("ReviewPromptNotSaved", &error);
                }
            }
        }
        let was_continuous = self.session.is_continuous_review_active();
        let was_manual = self.session.is_manual_presentation_in_progress();
        if self.session.is_presentation_in_progress() {
            let _ = self.session.complete_presentation_with_outcome(
                prompt.recorded_outcome.unwrap_or(ReviewOutcome::NoResult),
                has_more,
            );
        }
        let series_ended = was_continuous && !self.session.is_continuous_review_active();
        if series_ended || !was_continuous {
            self.presented_card_ids.clear();
        }
        if self.is_closed {
            return;
        }
        if prompt.event.is_some() {
            self.last_review_card_id = Some(prompt.card.id.clone());
        }
        self.display.complete_question();
        self.character_events
            .push(CharacterEvent::CompleteSolicitation {
                solicitation_id: prompt.solicitation_id.clone(),
                outcome: prompt
                    .recorded_outcome
                    .map(|outcome| outcome_name(outcome).to_owned()),
            });
        if (series_ended || (was_manual && !was_continuous))
            && self.settings.auto_hide_companion_after_series
            && !prompt.storage_failure
        {
            self.hide_companion();
        }
        if prompt.storage_failure {
            self.session.pause();
            self.presented_card_ids.clear();
        }
        self.refresh_display_pause();
    }

    // ---------- Invitations ----------

    fn has_eligible_scheduled_review_card(&mut self) -> bool {
        if self.is_closed
            || self.system_locked
            || self.system_suspended
            || !self.session.can_present()
            || self.session.is_continuous_review_active()
            || self.display.is_question_displayed
            || self.prompt.is_some()
        {
            return false;
        }
        let ids: Vec<String> = self
            .selected_review_packages()
            .iter()
            .map(|package| package.package.id.clone())
            .collect();
        if ids.is_empty() {
            return false;
        }
        let excluded = if self.session.is_series_active() {
            self.presented_card_ids.clone()
        } else {
            HashSet::new()
        };
        let result = self.database.open().and_then(|connection| {
            get_next_review_card_id(
                &connection,
                &ids,
                self.settings.review_package_percentages.as_ref(),
                self.last_review_card_id.as_deref(),
                &excluded,
                rand_sample(),
            )
        });
        match result {
            Ok(card) => card.is_some(),
            Err(error) => {
                self.session.pause();
                self.presented_card_ids.clear();
                self.dismiss_scheduled_review_invitation();
                self.storage_notice("ReviewPromptNotSaved", &error);
                false
            }
        }
    }

    fn refresh_scheduled_review_invitation(&mut self) {
        if let Some(until) = self.invitation_snoozed_until {
            if Utc::now() < until {
                return;
            }
            self.invitation_snoozed_until = None;
        }
        if self.has_eligible_scheduled_review_card() {
            self.show_invitation();
            return;
        }
        self.dismiss_scheduled_review_invitation();
    }

    fn show_invitation(&mut self) {
        if self.display.try_show_invitation() && !self.invitation_window_open {
            self.invitation_window_open = true;
            self.invitation_visible = true;
        }
    }

    fn dismiss_scheduled_review_invitation(&mut self) {
        self.display.dismiss_invitation();
        self.invitation_window_open = false;
        self.invitation_visible = false;
    }

    pub fn invitation_start(&mut self) {
        if !self.invitation_window_open {
            return;
        }
        self.invitation_snoozed_until = None;
        self.dismiss_scheduled_review_invitation();
        if self.has_eligible_scheduled_review_card() {
            self.present_next_review_card(false, false, false, false, false);
        }
    }

    pub fn invitation_snooze(&mut self) {
        if !self.invitation_window_open {
            return;
        }
        self.invitation_snoozed_until =
            Some(Utc::now() + Duration::minutes(self.settings.review_snooze_minutes));
        self.dismiss_scheduled_review_invitation();
        if self.settings.auto_hide_companion_after_series {
            self.hide_companion();
        }
    }

    // ---------- Companion ----------

    /// `CompanionWindow_ClickRequested`.
    pub fn companion_click(&mut self) {
        match self.display.state {
            DisplayState::Invitation => {
                if self.invitation_window_open {
                    self.invitation_visible = !self.invitation_visible;
                } else {
                    self.show_invitation();
                }
                return;
            }
            DisplayState::Question => {
                self.toggle_prompt_visibility();
                return;
            }
            _ => {}
        }
        if self
            .invitation_snoozed_until
            .is_some_and(|until| Utc::now() < until)
        {
            if self.has_eligible_scheduled_review_card() {
                self.show_invitation();
            }
            return;
        }
        self.refresh_scheduled_review_invitation();
        if self.display.is_invitation_displayed {
            self.invitation_window_open = true;
            self.invitation_visible = true;
            return;
        }
        self.present_manual_review(true);
    }

    pub fn hide_companion(&mut self) {
        if self.display.is_hidden {
            return;
        }
        self.close_prompt_if_open();
        self.display.try_hide();
        self.invitation_window_open = false;
        self.invitation_visible = false;
    }

    pub fn toggle_companion_visibility(&mut self) {
        if self.display.is_hidden {
            if !self.teams_meeting_active {
                self.display.show();
            }
        } else {
            self.hide_companion();
        }
    }

    pub fn toggle_assistant(&mut self) {
        if self.session.is_active() {
            self.update_assistant_state(false);
        } else {
            self.start_assistant();
        }
    }

    /// `ToggleCompanionWandering`.
    pub fn toggle_wandering(&mut self) {
        let mut settings = self.settings.clone();
        settings.companion_wandering_enabled = !settings.companion_wandering_enabled;
        let result = self
            .database
            .open()
            .and_then(|connection| crate::storage::settings::save_settings(&connection, &settings));
        match result {
            Ok(()) => self.settings.companion_wandering_enabled = settings.companion_wandering_enabled,
            Err(error) => self.storage_notice("PreferencesFailure", &error),
        }
    }

    /// `CompanionWindow_PositionCommitted`.
    pub fn save_companion_position(&mut self, monitor_device_id: &str, x: f64, y: f64) {
        let result = self.database.open().and_then(|connection| {
            crate::storage::settings::save_companion_position(&connection, monitor_device_id, x, y)
        });
        match result {
            Ok(()) => {
                self.settings.monitor_device_id = Some(monitor_device_id.to_owned());
                self.settings.position_x = Some(x);
                self.settings.position_y = Some(y);
            }
            Err(error) => self.storage_notice("PreferencesFailure", &error),
        }
    }

    /// Flags read by the 40 ms motion timer without building a full snapshot.
    pub fn motion_flags(&self) -> MotionFlags {
        MotionFlags {
            visible: self.should_show_companion(),
            assistant_active: self.session.is_active(),
            question_displayed: self.prompt.as_ref().is_some_and(|prompt| prompt.visible),
            wandering_enabled: self.settings.companion_wandering_enabled,
        }
    }

    pub fn close(&mut self) {
        self.is_closed = true;
        self.session.close();
        self.presented_card_ids.clear();
        let needs_finalize = self
            .prompt
            .as_ref()
            .is_some_and(|prompt| prompt.event.is_some() && !prompt.finalized);
        if needs_finalize {
            self.finalize_prompt(ReviewOutcome::NoResult);
        }
        self.prompt = None;
        self.dismiss_scheduled_review_invitation();
    }

    pub fn should_show_companion(&self) -> bool {
        self.companion_started && !self.display.is_hidden && !self.teams_meeting_active
    }

    // ---------- Views ----------

    fn next_question_countdown(&self) -> String {
        format(
            "NextQuestionScheduled",
            self.language(),
            &[&format_countdown(
                self.session.time_until_next_presentation(),
            )],
        )
    }

    fn snooze_countdown(&self) -> Option<String> {
        let until = self.invitation_snoozed_until?;
        let remaining = until - Utc::now();
        if remaining <= Duration::zero() {
            return None;
        }
        Some(format(
            "SnoozedReviewRemaining",
            self.language(),
            &[&format_countdown(remaining)],
        ))
    }

    fn review_schedule_summary(&self) -> String {
        let language = self.language();
        if !self.settings.use_fixed_schedule {
            return format(
                "IntervalScheduleSummary",
                language,
                &[
                    &(self.settings.interval_seconds / 60),
                    &self.settings.questions_per_series,
                ],
            );
        }
        let slots = self.settings.daily_review_slots.clone().unwrap_or_default();
        if slots.is_empty() {
            return text("NoDailyScheduleConfigured", language);
        }
        let items: Vec<String> = slots
            .iter()
            .map(|slot| {
                format(
                    "DailyScheduleSummarySlot",
                    language,
                    &[&slot.time, &slot.questions],
                )
            })
            .collect();
        format("DailyScheduleSummary", language, &[&items.join(", ")])
    }

    fn manual_review_unavailable_reason(
        &self,
        has_package: bool,
        detecting: bool,
    ) -> Option<String> {
        if detecting {
            return Some(self.t("TeamsDetectionInProgress"));
        }
        if !has_package {
            return Some(self.t("SelectPackageForReview"));
        }
        if !self.session.is_active() {
            return Some(self.t(if self.teams_meeting_active {
                "AssistantPausedForTeams"
            } else {
                "ManualReviewRequiresAssistant"
            }));
        }
        if !self.session.can_present_manually() {
            return Some(self.t("ManualReviewAlreadyInProgress"));
        }
        None
    }

    fn next_series_status(&mut self, has_package: bool) -> String {
        if self.teams_meeting_active {
            return self.t("AssistantPausedForTeams");
        }
        if !has_package {
            return self.t("SelectPackageForReview");
        }
        if self.prompt.is_some() {
            if self.session.is_manual_infinite_review() {
                return self.t("InfiniteReviewInProgress");
            }
            return if self.session.is_series_active() {
                format(
                    "SeriesInProgress",
                    self.language(),
                    &[
                        &(self.session.questions_presented_in_series() + 1),
                        &self.session.series_target(),
                    ],
                )
            } else {
                self.t("ManualReviewInProgress")
            };
        }
        if !self.session.is_active() {
            return self.t("AssistantStopped");
        }
        if self.session.is_manual_infinite_review() {
            return self.t("InfiniteReviewInProgress");
        }
        if self.session.is_series_active() {
            return self.t("NextSeriesQuestionAvailable");
        }
        if self.session.can_present() {
            self.t("NextSeriesAvailable")
        } else {
            self.next_question_countdown()
        }
    }

    pub fn snapshot(&mut self) -> Snapshot {
        // `CloseBubblePreview` when a real question takes the bubble's place.
        if self.prompt.is_some() {
            self.bubble_preview = false;
        }
        let packages = self.selected_review_packages();
        let has_package = !packages.is_empty();
        let detecting = self.pause_teams_detection_pending();
        let language = self.language().to_owned();
        let active_package_status = match packages.len() {
            0 => self.t("NoActivePackageStatus"),
            1 => format(
                "ActivePackageStatus",
                &language,
                &[&packages[0].package.name],
            ),
            _ => format(
                "ReviewPackagesStatus",
                &language,
                &[&packages
                    .iter()
                    .map(|package| package.package.name.clone())
                    .collect::<Vec<_>>()
                    .join(", ")],
            ),
        };
        let next_series_status = self.next_series_status(has_package);
        let reason = self.manual_review_unavailable_reason(has_package, detecting);
        let countdown = match self.snooze_countdown() {
            Some(value) => Some(value),
            None if has_package && self.session.is_active() && self.prompt.is_none() => {
                Some(if self.session.can_present() {
                    self.t("NextSeriesQuestionAvailable")
                } else {
                    self.next_question_countdown()
                })
            }
            None => None,
        };
        let home = HomeView {
            assistant_status: self.t(if self.teams_meeting_active {
                "AssistantPausedForTeams"
            } else if self.session.is_active() {
                "AssistantRunning"
            } else {
                "AssistantStopped"
            }),
            active_package_status,
            next_series_status,
            review_summary: self.review_schedule_summary(),
            teams_failure_visible: self.teams_detection_failed
                && self.settings.pause_during_teams_meetings,
            package_hint_visible: !has_package,
            start_enabled: !self.teams_meeting_active
                && !detecting
                && !self.session.is_active()
                && has_package,
            pause_enabled: self.session.is_active() || self.teams_meeting_active,
            present_enabled: reason.is_none(),
            present_unavailable_reason: reason,
            companion_visibility_label: self.t(if self.display.is_hidden {
                "ShowCompanion"
            } else {
                "HideCompanion"
            }),
            companion_visibility_enabled: !self.teams_meeting_active || !self.display.is_hidden,
        };
        let companion = CompanionView {
            visible: self.should_show_companion(),
            display_state: self.display.state,
            is_assistant_active: self.session.is_active(),
            is_continuous_review_active: self.session.is_continuous_review_active(),
            is_question_displayed: self.prompt.as_ref().is_some_and(|prompt| prompt.visible),
            is_invitation_displayed: self.invitation_window_open && self.invitation_visible,
            wandering_enabled: self.settings.companion_wandering_enabled,
            next_question_countdown: countdown,
        };
        let invitation =
            (self.invitation_window_open && self.should_show_companion()).then(|| InvitationView {
                visible: self.invitation_visible,
                snooze_minutes: self.settings.review_snooze_minutes,
                snooze_label: format(
                    "SnoozeReview",
                    &language,
                    &[&self.settings.review_snooze_minutes],
                ),
            });
        let prompt = self.prompt.as_ref().map(|prompt| {
            let level = prompt
                .event
                .as_ref()
                .map_or(prompt.card.review_level, |event| event.level_before);
            let label = |outcome| {
                let next = calculate_next_level(level as i32, outcome).unwrap_or(level as i32);
                format("ReviewLevelChange", &language, &[&level, &next])
            };
            PromptView {
                solicitation_id: prompt.solicitation_id.clone(),
                event_id: prompt.event.as_ref().map(|event| event.id.clone()),
                card: prompt.card.clone(),
                package_name: prompt.package_name.clone(),
                visible: prompt.visible && self.should_show_companion(),
                counter: prompt.counter.and_then(|(number, total)| match total {
                    Some(total) => Some(format!("{number}/{total}")),
                    None => (number >= 2).then(|| number.to_string()),
                }),
                level_labels: [
                    label(ReviewOutcome::Again),
                    label(ReviewOutcome::Hard),
                    label(ReviewOutcome::Good),
                    label(ReviewOutcome::Easy),
                ],
            }
        });
        Snapshot {
            language,
            theme: self.settings.ui_theme.clone(),
            avatar_preset_id: self.settings.avatar_preset_id.clone(),
            avatar_size_percent: self.settings.avatar_size_percent,
            bubble_size_percent: self.settings.bubble_size_percent,
            settings: self.settings.clone(),
            packages: self.packages.clone(),
            home,
            companion,
            invitation,
            prompt,
            bubble_preview: self.bubble_preview && self.prompt.is_none() && self.should_show_companion(),
        }
    }
}

fn slots(settings: &AppSettings) -> Vec<Slot> {
    settings
        .daily_review_slots
        .iter()
        .flatten()
        .filter_map(|slot| {
            let time = chrono::NaiveTime::parse_from_str(&slot.time, "%H:%M").ok()?;
            Some(Slot {
                time,
                questions: slot.questions,
            })
        })
        .collect()
}

fn rand_sample() -> f64 {
    let bytes = *uuid::Uuid::new_v4().as_bytes();
    let value = u64::from_le_bytes(bytes[..8].try_into().expect("eight bytes")) >> 11;
    value as f64 / (1u64 << 53) as f64
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::storage::settings::save_settings;
    use rusqlite::params;

    fn controller_with_cards(count: usize) -> (Controller, std::path::PathBuf) {
        let directory =
            std::env::temp_dir().join(format!("certifbuddy-controller-{}", uuid::Uuid::new_v4()));
        let database = LocalDatabase::new(directory.join("certif-buddy.db"));
        database.initialize().unwrap();
        let connection = database.open().unwrap();
        connection
            .execute("INSERT INTO packages (id, name, created_at, updated_at) VALUES ('P1', 'Azure', '2026-01-01T00:00:00.000Z', '2026-01-01T00:00:00.000Z')", [])
            .unwrap();
        for position in 0..count {
            let id = uuid::Uuid::new_v4().to_string();
            connection
                .execute(
                    "INSERT INTO cards (id, package_id, position, question, answer, created_at, uid) VALUES (?1, 'P1', ?2, 'Q', 'A', '2026-01-01T00:00:00.000Z', ?1)",
                    params![id, position as i64],
                )
                .unwrap();
            connection
                .execute("INSERT INTO card_review_state (card_id, level, due_at) VALUES (?1, 0, '2026-01-01T00:00:00.000Z')", [&id])
                .unwrap();
        }
        let mut settings = get_settings(&connection).unwrap();
        settings.active_package_id = Some("P1".into());
        settings.pause_during_teams_meetings = false;
        save_settings(&connection, &settings).unwrap();
        drop(connection);
        let mut controller = Controller::new(database).unwrap();
        controller.companion_started = true;
        (controller, directory)
    }

    #[test]
    fn starting_presents_a_question_and_answer_records_it() {
        let (mut controller, directory) = controller_with_cards(2);
        controller.start_assistant();
        let snapshot = controller.snapshot();
        assert!(snapshot.home.pause_enabled);
        let id = snapshot.prompt.unwrap().solicitation_id;
        controller.prompt_answer(&id, ReviewOutcome::Good);
        assert!(controller.snapshot().prompt.is_none());
        let connection = controller.database.open().unwrap();
        let answered: i64 = connection
            .query_row(
                "SELECT COUNT(*) FROM review_events WHERE outcome = 'good'",
                [],
                |row| row.get(0),
            )
            .unwrap();
        assert_eq!(answered, 1);
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn pausing_closes_the_prompt_as_no_result() {
        let (mut controller, directory) = controller_with_cards(1);
        controller.start_assistant();
        assert!(controller.snapshot().prompt.is_some());
        controller.pause_assistant();
        assert!(controller.snapshot().prompt.is_none());
        let connection = controller.database.open().unwrap();
        let outcome: String = connection
            .query_row("SELECT outcome FROM review_events", [], |row| row.get(0))
            .unwrap();
        assert_eq!(outcome, "no_result");
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn another_question_marks_the_previous_one_as_passed() {
        let (mut controller, directory) = controller_with_cards(2);
        controller.start_assistant();
        let prompt = controller.snapshot().prompt.unwrap();
        controller.prompt_another(&prompt.solicitation_id);
        let second = controller.snapshot().prompt.unwrap().card.id;
        assert_ne!(prompt.card.id, second);
        let connection = controller.database.open().unwrap();
        let outcome: String = connection
            .query_row(
                "SELECT outcome FROM review_events WHERE card_id = ?1",
                [&prompt.card.id],
                |row| row.get(0),
            )
            .unwrap();
        assert_eq!(outcome, "passed");
        drop(connection);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn starting_without_cards_shows_the_v1_warning() {
        let (mut controller, directory) = controller_with_cards(0);
        controller.start_assistant();
        assert_eq!(controller.notices.len(), 1);
        assert_eq!(controller.notices[0].kind, NoticeKind::Warning);
        assert!(!controller.snapshot().home.pause_enabled);
        std::fs::remove_dir_all(directory).unwrap();
    }

    #[test]
    fn countdown_rounds_up_to_the_second() {
        assert_eq!(
            format_countdown(Duration::milliseconds(3_600_001)),
            "01:00:01"
        );
        assert_eq!(format_countdown(Duration::seconds(-5)), "00:00:00");
    }
}
