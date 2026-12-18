use chrono::{DateTime, Duration, Utc};

use super::schedule::{Slot, next_slot};
use crate::review_scheduler::ReviewOutcome;

pub const MINIMUM_INTERVAL_MINUTES: i64 = 1;
pub const MAXIMUM_INTERVAL_MINUTES: i64 = i32::MAX as i64 / 60;

type Clock = Box<dyn Fn() -> DateTime<Utc> + Send + Sync>;
type Scheduler = Box<dyn Fn(&[Slot], DateTime<Utc>) -> Option<(DateTime<Utc>, i64)> + Send + Sync>;

/// Faithful port of `CertifBuddy.Core.AssistantSession`.
pub struct AssistantSession {
    clock: Clock,
    scheduler: Scheduler,
    interval: Duration,
    questions_per_series: i64,
    series_target: i64,
    questions_presented_in_series: i64,
    next_presentation_at: DateTime<Utc>,
    has_started: bool,
    is_enabled: bool,
    is_suspended: bool,
    is_closed: bool,
    is_presentation_in_progress: bool,
    is_series_active: bool,
    is_manual_presentation: bool,
    is_manual_series: bool,
    is_manual_infinite_review: bool,
    is_paused_manual_infinite_review: bool,
    is_paused_manual_presentation: bool,
    use_fixed_schedule: bool,
    daily_slots: Vec<Slot>,
    next_slot_questions: i64,
}

fn validate_interval(interval: Duration) -> Result<(), String> {
    if interval < Duration::minutes(MINIMUM_INTERVAL_MINUTES)
        || interval > Duration::minutes(MAXIMUM_INTERVAL_MINUTES)
    {
        return Err("L’intervalle doit être d’au moins 1 minute.".into());
    }
    Ok(())
}

fn validate_slots(slots: &[Slot], enabled: bool) -> Result<Vec<Slot>, String> {
    let mut result = slots.to_vec();
    let mut times: Vec<_> = result.iter().map(|slot| slot.time).collect();
    times.sort();
    times.dedup();
    if (enabled && result.is_empty())
        || result.iter().any(|slot| {
            slot.questions < 1
                || chrono::Timelike::second(&slot.time) != 0
                || chrono::Timelike::nanosecond(&slot.time) != 0
        })
        || times.len() != result.len()
    {
        return Err(
            "Les horaires doivent être uniques, à la minute, avec un nombre de questions positif."
                .into(),
        );
    }
    result.sort_by_key(|slot| slot.time);
    Ok(result)
}

impl AssistantSession {
    pub fn new(
        initially_active: bool,
        interval: Duration,
        questions_per_series: i64,
        use_fixed_schedule: bool,
        slots: &[Slot],
    ) -> Result<Self, String> {
        Self::with_clock(
            initially_active,
            interval,
            questions_per_series,
            use_fixed_schedule,
            slots,
            Box::new(Utc::now),
            Box::new(|slots, now| next_slot(slots, now, &chrono::Local)),
        )
    }

    pub fn with_clock(
        initially_active: bool,
        interval: Duration,
        questions_per_series: i64,
        use_fixed_schedule: bool,
        slots: &[Slot],
        clock: Clock,
        scheduler: Scheduler,
    ) -> Result<Self, String> {
        validate_interval(interval)?;
        if questions_per_series < 1 {
            return Err("Le nombre de questions par série doit être positif.".into());
        }
        let now = clock();
        let mut session = Self {
            clock,
            scheduler,
            interval,
            questions_per_series,
            series_target: 0,
            questions_presented_in_series: 0,
            next_presentation_at: now
                + if initially_active {
                    interval
                } else {
                    Duration::zero()
                },
            has_started: initially_active,
            is_enabled: initially_active,
            is_suspended: false,
            is_closed: false,
            is_presentation_in_progress: false,
            is_series_active: false,
            is_manual_presentation: false,
            is_manual_series: false,
            is_manual_infinite_review: false,
            is_paused_manual_infinite_review: false,
            is_paused_manual_presentation: false,
            // Force the first SetSchedule call to apply, as v1 starts with an empty schedule.
            use_fixed_schedule: false,
            daily_slots: Vec::new(),
            next_slot_questions: 0,
        };
        session.set_schedule(use_fixed_schedule, slots)?;
        Ok(session)
    }

    fn now(&self) -> DateTime<Utc> {
        (self.clock)()
    }

    pub fn is_active(&self) -> bool {
        self.is_enabled && !self.is_suspended && !self.is_closed
    }

    pub fn is_enabled(&self) -> bool {
        self.is_enabled
    }

    pub fn is_suspended(&self) -> bool {
        self.is_suspended
    }

    pub fn is_series_active(&self) -> bool {
        self.is_series_active
    }

    pub fn is_manual_infinite_review(&self) -> bool {
        self.is_manual_infinite_review
    }

    pub fn is_continuous_review_active(&self) -> bool {
        self.is_series_active || self.is_manual_infinite_review
    }

    pub fn series_target(&self) -> i64 {
        self.series_target
    }

    pub fn is_presentation_in_progress(&self) -> bool {
        self.is_presentation_in_progress
    }

    pub fn is_manual_presentation_in_progress(&self) -> bool {
        self.is_presentation_in_progress && self.is_manual_presentation
    }

    pub fn questions_presented_in_series(&self) -> i64 {
        self.questions_presented_in_series
    }

    pub fn next_presentation_at(&self) -> DateTime<Utc> {
        self.next_presentation_at
    }

    pub fn uses_fixed_schedule(&self) -> bool {
        self.use_fixed_schedule
    }

    pub fn time_until_next_presentation(&self) -> Duration {
        let remaining = self.next_presentation_at - self.now();
        if remaining > Duration::zero() {
            remaining
        } else {
            Duration::zero()
        }
    }

    pub fn will_end_series_after_current_presentation(&self) -> bool {
        !self.is_manual_infinite_review
            && (!self.is_series_active
                || self.questions_presented_in_series >= self.series_target - 1)
    }

    pub fn start(&mut self) {
        if self.is_closed || self.is_enabled {
            return;
        }
        self.is_enabled = true;
        self.next_presentation_at = self.now()
            + if self.has_started {
                self.interval
            } else {
                Duration::zero()
            };
        self.has_started = true;
        if self.use_fixed_schedule {
            self.schedule_next();
        }
    }

    pub fn start_immediately(&mut self) {
        if self.is_closed || self.is_enabled {
            return;
        }
        self.is_enabled = true;
        self.next_presentation_at = self.now();
        self.has_started = true;
        if self.use_fixed_schedule {
            self.schedule_next();
        }
    }

    pub fn pause(&mut self) {
        self.is_enabled = false;
        self.reset_series();
    }

    /// `CanPresent` (it may advance a missed fixed slot, as in v1).
    pub fn can_present(&mut self) -> bool {
        if self.use_fixed_schedule
            && !self.is_continuous_review_active()
            && !self.is_presentation_in_progress
            && self.now() >= self.next_presentation_at + Duration::minutes(1)
        {
            self.schedule_next();
        }
        let can_continue_paused_infinite =
            self.is_paused_manual_infinite_review && !self.is_suspended && !self.is_closed;
        (self.is_active() || can_continue_paused_infinite)
            && !self.is_presentation_in_progress
            && (self.is_continuous_review_active() || self.now() >= self.next_presentation_at)
    }

    pub fn can_present_manually(&self) -> bool {
        self.is_active() && !self.is_presentation_in_progress && !self.is_continuous_review_active()
    }

    pub fn can_present_once_while_paused(&self) -> bool {
        !self.is_enabled
            && !self.is_suspended
            && !self.is_closed
            && !self.is_presentation_in_progress
            && !self.is_series_active
            && !self.is_manual_infinite_review
    }

    pub fn try_begin_presentation(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present() {
            return false;
        }
        if !self.is_series_active && !self.is_manual_infinite_review {
            self.is_series_active = true;
            self.series_target = if self.use_fixed_schedule {
                self.next_slot_questions
            } else {
                self.questions_per_series
            };
            self.questions_presented_in_series = 0;
        }
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = false;
        self.has_started = true;
        true
    }

    pub fn try_begin_manual_presentation(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present_manually() {
            return false;
        }
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = true;
        self.has_started = true;
        true
    }

    pub fn try_begin_paused_manual_presentation(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present_once_while_paused() {
            return false;
        }
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = true;
        self.is_paused_manual_presentation = true;
        true
    }

    pub fn try_begin_paused_manual_infinite_review(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present_once_while_paused() {
            return false;
        }
        self.is_manual_infinite_review = true;
        self.is_paused_manual_infinite_review = true;
        self.questions_presented_in_series = 0;
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = true;
        true
    }

    pub fn try_begin_manual_series_presentation(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present_manually() {
            return false;
        }
        if self.use_fixed_schedule {
            let _ = self.can_present();
            self.series_target = self.next_slot_questions;
            if let Some((at, questions)) =
                (self.scheduler)(&self.daily_slots, self.next_presentation_at)
            {
                self.next_presentation_at = at;
                self.next_slot_questions = questions;
            }
        } else {
            self.series_target = self.questions_per_series;
        }
        self.is_series_active = true;
        self.is_manual_series = true;
        self.is_manual_infinite_review = false;
        self.questions_presented_in_series = 0;
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = true;
        self.has_started = true;
        true
    }

    pub fn try_begin_manual_infinite_review(&mut self, has_eligible_card: bool) -> bool {
        if !has_eligible_card || !self.can_present_manually() {
            return false;
        }
        self.is_manual_infinite_review = true;
        self.is_series_active = false;
        self.is_manual_series = false;
        self.questions_presented_in_series = 0;
        self.is_presentation_in_progress = true;
        self.is_manual_presentation = true;
        self.has_started = true;
        true
    }

    pub fn complete_presentation_with_outcome(
        &mut self,
        outcome: ReviewOutcome,
        has_more_eligible_cards: bool,
    ) -> Result<(), String> {
        self.complete_presentation(has_more_eligible_cards && outcome != ReviewOutcome::NoResult)
    }

    pub fn complete_presentation(&mut self, has_more_eligible_cards: bool) -> Result<(), String> {
        if !self.is_presentation_in_progress {
            return Err("Aucune sollicitation n’est en cours de présentation.".into());
        }
        self.is_presentation_in_progress = false;
        if self.is_closed {
            self.is_manual_presentation = false;
            self.is_paused_manual_presentation = false;
            return Ok(());
        }
        self.has_started = true;
        if self.is_paused_manual_presentation {
            self.is_manual_presentation = false;
            self.is_paused_manual_presentation = false;
            return Ok(());
        }
        if self.is_manual_presentation && !self.is_manual_series && !self.is_manual_infinite_review
        {
            self.is_manual_presentation = false;
            return Ok(());
        }
        self.is_manual_presentation = false;
        if self.is_manual_infinite_review {
            self.questions_presented_in_series += 1;
            if !has_more_eligible_cards {
                self.end_series();
                return Ok(());
            }
            if !self.is_paused_manual_infinite_review {
                self.next_presentation_at = self.now();
            }
            return Ok(());
        }
        if !self.is_series_active {
            self.schedule_next();
            return Ok(());
        }
        self.questions_presented_in_series += 1;
        if !has_more_eligible_cards || self.questions_presented_in_series >= self.series_target {
            let reset_manual_interval = self.is_manual_series && !self.use_fixed_schedule;
            self.end_series();
            if reset_manual_interval {
                self.schedule_next();
            }
            return Ok(());
        }
        if !self.is_manual_series {
            self.next_presentation_at = self.now();
        }
        Ok(())
    }

    pub fn end_series(&mut self) {
        if self.is_closed {
            return;
        }
        let is_manual_series = self.is_manual_series;
        let is_paused_infinite = self.is_paused_manual_infinite_review;
        self.reset_series();
        self.has_started = true;
        if !is_manual_series && !is_paused_infinite {
            self.schedule_next();
        }
    }

    pub fn set_interval(&mut self, interval: Duration) -> Result<(), String> {
        validate_interval(interval)?;
        if self.interval == interval {
            return Ok(());
        }
        self.interval = interval;
        if self.has_started && !self.is_series_active && !self.use_fixed_schedule {
            self.next_presentation_at = self.now() + self.interval;
        }
        Ok(())
    }

    pub fn set_questions_per_series(&mut self, questions: i64) -> Result<(), String> {
        if questions < 1 {
            return Err("Le nombre de questions par série doit être positif.".into());
        }
        self.questions_per_series = questions;
        Ok(())
    }

    pub fn set_schedule(&mut self, use_fixed_schedule: bool, slots: &[Slot]) -> Result<(), String> {
        let validated = validate_slots(slots, use_fixed_schedule)?;
        if self.use_fixed_schedule == use_fixed_schedule && self.daily_slots == validated {
            return Ok(());
        }
        self.use_fixed_schedule = use_fixed_schedule;
        self.daily_slots = validated;
        if !self.is_series_active {
            self.schedule_next();
        }
        Ok(())
    }

    pub fn suspend(&mut self) {
        self.is_suspended = true;
        self.reset_series();
    }

    pub fn resume(&mut self) {
        if !self.is_suspended {
            return;
        }
        self.is_suspended = false;
        if self.is_enabled && self.has_started {
            self.schedule_next();
        }
    }

    pub fn close(&mut self) {
        self.is_closed = true;
        self.is_enabled = false;
        self.reset_series();
    }

    fn reset_series(&mut self) {
        self.is_series_active = false;
        self.is_manual_series = false;
        self.is_manual_infinite_review = false;
        self.is_paused_manual_infinite_review = false;
        self.series_target = 0;
        self.questions_presented_in_series = 0;
    }

    fn schedule_next(&mut self) {
        let now = self.now();
        if self.use_fixed_schedule {
            if let Some((at, questions)) = (self.scheduler)(&self.daily_slots, now) {
                self.next_presentation_at = at;
                self.next_slot_questions = questions;
            }
        } else {
            self.next_presentation_at = now + self.interval;
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::sync::{Arc, Mutex};

    fn session(active: bool, questions: i64) -> (AssistantSession, Arc<Mutex<DateTime<Utc>>>) {
        let now = Arc::new(Mutex::new(
            DateTime::parse_from_rfc3339("2026-03-10T08:00:00Z")
                .unwrap()
                .with_timezone(&Utc),
        ));
        let clock = now.clone();
        let session = AssistantSession::with_clock(
            active,
            Duration::minutes(10),
            questions,
            false,
            &[],
            Box::new(move || *clock.lock().unwrap()),
            Box::new(|slots, now| next_slot(slots, now, &Utc)),
        )
        .unwrap();
        (session, now)
    }

    fn advance(clock: &Arc<Mutex<DateTime<Utc>>>, minutes: i64) {
        *clock.lock().unwrap() += Duration::minutes(minutes);
    }

    #[test]
    fn first_start_presents_immediately_then_waits_the_interval_after_series() {
        let (mut session, clock) = session(false, 2);
        session.start();
        assert!(session.try_begin_presentation(true));
        session.complete_presentation(true).unwrap();
        assert!(session.is_series_active());
        assert!(session.try_begin_presentation(true));
        session.complete_presentation(true).unwrap();
        assert!(!session.is_series_active());
        assert!(!session.can_present());
        advance(&clock, 10);
        assert!(session.can_present());
    }

    #[test]
    fn restarting_after_pause_waits_the_interval_and_pause_resets_series() {
        let (mut session, clock) = session(false, 3);
        session.start();
        assert!(session.try_begin_presentation(true));
        session.complete_presentation(true).unwrap();
        session.pause();
        assert!(!session.is_series_active());
        session.start();
        assert!(!session.can_present());
        advance(&clock, 10);
        assert!(session.can_present());
    }

    #[test]
    fn manual_presentations_follow_v1_modes() {
        let (mut session, _) = session(true, 2);
        assert!(session.try_begin_manual_presentation(true));
        assert!(session.is_manual_presentation_in_progress());
        session.complete_presentation(true).unwrap();
        assert!(!session.is_series_active());

        assert!(session.try_begin_manual_series_presentation(true));
        session.complete_presentation(true).unwrap();
        assert!(session.is_series_active());
        assert!(session.try_begin_presentation(true));
        session.complete_presentation(true).unwrap();
        assert!(!session.is_series_active());

        assert!(session.try_begin_manual_infinite_review(true));
        session
            .complete_presentation_with_outcome(ReviewOutcome::Good, true)
            .unwrap();
        assert!(session.is_manual_infinite_review());
        assert!(session.try_begin_presentation(true));
        session
            .complete_presentation_with_outcome(ReviewOutcome::NoResult, true)
            .unwrap();
        assert!(!session.is_manual_infinite_review());
    }

    #[test]
    fn paused_presentations_do_not_change_paused_state() {
        let (mut session, _) = session(false, 1);
        assert!(session.try_begin_paused_manual_presentation(true));
        session.complete_presentation(true).unwrap();
        assert!(!session.is_enabled());
        assert!(session.try_begin_paused_manual_infinite_review(true));
        session.complete_presentation(true).unwrap();
        assert!(session.can_present());
        assert!(session.try_begin_presentation(true));
        session.complete_presentation(false).unwrap();
        assert!(!session.is_manual_infinite_review());
        assert!(!session.is_enabled());
        assert!(session.complete_presentation(true).is_err());
    }

    #[test]
    fn suspension_blocks_presentations_until_resume() {
        let (mut session, clock) = session(true, 1);
        advance(&clock, 10);
        session.suspend();
        assert!(!session.can_present());
        session.resume();
        assert!(!session.can_present());
        advance(&clock, 10);
        assert!(session.can_present());
        assert!(!session.try_begin_presentation(false));
    }

    #[test]
    fn fixed_schedule_uses_slot_size_and_skips_missed_slots() {
        let (mut session, clock) = session(true, 1);
        let slot = Slot {
            time: chrono::NaiveTime::from_hms_opt(9, 0, 0).unwrap(),
            questions: 4,
        };
        session.set_schedule(true, &[slot]).unwrap();
        assert_eq!(
            session.next_presentation_at().to_rfc3339(),
            "2026-03-10T09:00:00+00:00"
        );
        advance(&clock, 60);
        assert!(session.try_begin_presentation(true));
        assert_eq!(session.series_target(), 4);
        session.complete_presentation(false).unwrap();
        assert!(!session.is_series_active());
        advance(&clock, 24 * 60 + 2);
        assert!(!session.can_present());
        assert_eq!(
            session.next_presentation_at().to_rfc3339(),
            "2026-03-12T09:00:00+00:00"
        );
        assert!(session.set_schedule(true, &[]).is_err());
    }
}
