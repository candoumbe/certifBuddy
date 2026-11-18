using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class AssistantSessionTests
{
    private static readonly DateTimeOffset InitialTime =
        new(2026, 10, 20, 9, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void NewSession_IsInactiveUntilExplicitlyStarted()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);

        Assert.IsFalse(session.IsActive);

        session.Start();

        Assert.IsTrue(session.IsActive);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
    }

    [TestMethod]
    public void InitiallyActiveSession_WaitsAFullIntervalAfterManualApplicationLaunch()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            interval: TimeSpan.FromMinutes(10),
            timeProvider: timeProvider);

        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void CompletePresentation_EnforcesTheFullIntervalAndAllowsTheExactBoundary()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));

        session.CompletePresentation();

        timeProvider.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void PlannedSeries_PresentsTargetQuestionsWithoutWaitingBetweenThem()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        session.Start();

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        Assert.AreEqual(3L, session.SeriesTarget);
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.IsSeriesActive);
        Assert.IsTrue(session.CanPresent);

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.CanPresent);

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void SingleQuestionSeriesEndsAfterOneCardEvenWhenAnotherIsEligible()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 1);
        session.Start();

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
    }

    [TestMethod]
    public void SeriesTarget_ChangesApplyToTheNextSeriesOnly()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        session.SetQuestionsPerSeries(1);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.IsSeriesActive);
        Assert.AreEqual(2L, session.QuestionsPresentedInSeries);

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsFalse(session.IsSeriesActive);
    }

    [TestMethod]
    public void SeriesEndsEarlyWhenNoEligibleCardRemains()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: timeProvider,
            questionsPerSeries: 5);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));

        session.CompletePresentation(hasMoreEligibleCards: false);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void NoResultEndsTheCurrentSeriesEvenWhenAnotherCardIsEligible()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));

        session.CompletePresentation(ReviewOutcome.NoResult, hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void EndSeries_WithoutEligibleCardsDefersTheNextAttemptForTheConfiguredInterval()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();

        session.EndSeries();

        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(InitialTime + TimeSpan.FromMinutes(10), session.NextPresentationAt);
    }

    [TestMethod]
    public void PauseAndRestart_CancelsTheCurrentSeriesAndWaitsAFullInterval()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        session.Pause();
        Assert.IsFalse(session.IsSeriesActive);
        session.Start();
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void StartImmediately_AfterPauseAllowsAnEligibleSeriesWithoutWaiting()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        session.Pause();
        timeProvider.Advance(TimeSpan.FromMinutes(1));

        session.StartImmediately();

        Assert.IsTrue(session.IsActive);
        Assert.IsTrue(session.CanPresent);
        Assert.AreEqual(InitialTime + TimeSpan.FromMinutes(1), session.NextPresentationAt);
    }

    [TestMethod]
    public void Pause_DuringOpenQuestionCancelsSeriesAndAllowsSingleNoResultCompletion()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));

        session.Pause();

        Assert.IsFalse(session.IsActive);
        Assert.IsFalse(session.IsSeriesActive);
        session.CompletePresentation(ReviewOutcome.NoResult, hasMoreEligibleCards: true);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.ThrowsExactly<InvalidOperationException>(
            () => session.CompletePresentation(ReviewOutcome.NoResult, hasMoreEligibleCards: true));
    }

    [TestMethod]
    public void SuspendAndResume_CancelsTheCurrentSeriesAndWaitsAFullInterval()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        session.Suspend();
        Assert.IsFalse(session.IsSeriesActive);
        timeProvider.Advance(TimeSpan.FromHours(1));
        session.Resume();
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void ManualPresentation_DoesNotResetTheExistingCooldown()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: false);
        var scheduledPresentationAt = session.NextPresentationAt;
        timeProvider.Advance(TimeSpan.FromMinutes(2));

        Assert.IsTrue(session.TryBeginManualPresentation(hasEligibleCard: true));
        Assert.IsTrue(session.IsManualPresentationInProgress);
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.IsFalse(session.CanPresent);
        Assert.AreEqual(scheduledPresentationAt, session.NextPresentationAt);
        Assert.AreEqual(TimeSpan.FromMinutes(8), session.TimeUntilNextPresentation);
        timeProvider.Advance(TimeSpan.FromMinutes(8) - TimeSpan.FromTicks(1));
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromTicks(1));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void ManualPresentation_CannotInterruptAnActivePlannedSeries()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.TryBeginManualPresentation(hasEligibleCard: true));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void ManualPresentation_WithThreeQuestionsConfigured_RemainsOneOff()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 3);
        session.Start();

        Assert.IsTrue(session.TryBeginManualPresentation(hasEligibleCard: true));
        Assert.IsFalse(session.IsSeriesActive);
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
        Assert.IsTrue(session.CanPresentManually);
    }

    [TestMethod]
    public void ManualSeries_ResetsIntervalAfterCompletion()
    {
        var clock = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: clock,
            questionsPerSeries: 3);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: false);
        var scheduledPresentationAt = session.NextPresentationAt;
        clock.Advance(TimeSpan.FromMinutes(2));

        Assert.IsTrue(session.TryBeginManualSeriesPresentation(hasEligibleCard: true));
        Assert.IsTrue(session.IsManualPresentationInProgress);
        Assert.IsTrue(session.IsSeriesActive);
        Assert.AreEqual(3L, session.SeriesTarget);
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsTrue(session.IsSeriesActive);
        Assert.IsTrue(session.CanPresent);
        Assert.IsFalse(session.IsManualPresentationInProgress);
        Assert.AreEqual(scheduledPresentationAt, session.NextPresentationAt);

        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.IsSeriesActive);
        Assert.AreEqual(scheduledPresentationAt, session.NextPresentationAt);

        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(10), session.NextPresentationAt);
        Assert.IsFalse(session.CanPresent);
    }

    [TestMethod]
    public void ManualSeries_EndsEarlyAndResetsIntervalFromCompletionTime()
    {
        var clock = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: clock,
            questionsPerSeries: 2);
        session.Start();
        Assert.IsTrue(session.TryBeginManualSeriesPresentation(hasEligibleCard: true));
        clock.Advance(TimeSpan.FromMinutes(3));
        session.CompletePresentation(hasMoreEligibleCards: true);
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(10), session.NextPresentationAt);
        Assert.IsFalse(session.CanPresent);
        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void ManualInfiniteReview_ContinuesAfterAnswersAndEndsWithoutAResult()
    {
        var clock = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            timeProvider: clock,
            questionsPerSeries: 3);
        session.Start();
        var nextScheduledPresentationAt = session.NextPresentationAt;

        Assert.IsTrue(session.TryBeginManualInfiniteReview(hasEligibleCard: true));
        Assert.IsTrue(session.IsManualInfiniteReview);
        Assert.AreEqual(nextScheduledPresentationAt, session.NextPresentationAt);
        session.CompletePresentation(ReviewOutcome.Good, hasMoreEligibleCards: true);

        Assert.IsTrue(session.IsManualInfiniteReview);
        Assert.IsTrue(session.CanPresent);
        Assert.AreEqual(1L, session.QuestionsPresentedInSeries);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(ReviewOutcome.NoResult, hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsManualInfiniteReview);
        Assert.IsFalse(session.IsContinuousReviewActive);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
        Assert.AreEqual(clock.GetUtcNow().AddMinutes(10), session.NextPresentationAt);
        Assert.IsFalse(session.CanPresent);
    }

    [TestMethod]
    public void PausedManualPresentation_DoesNotResumeAssistantOrSchedule()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        Assert.IsTrue(session.CanPresentOnceWhilePaused);
        session.Start();
        session.Pause();
        var nextScheduledPresentationAt = session.NextPresentationAt;

        Assert.IsTrue(session.CanPresentOnceWhilePaused);
        Assert.IsTrue(session.TryBeginPausedManualPresentation(hasEligibleCard: true));
        session.CompletePresentation(ReviewOutcome.Good, hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsActive);
        Assert.IsTrue(session.CanPresentOnceWhilePaused);
        Assert.AreEqual(nextScheduledPresentationAt, session.NextPresentationAt);
        session.Suspend();
        Assert.IsFalse(session.CanPresentOnceWhilePaused);
    }

    [TestMethod]
    public void PausedManualInfiniteReview_ContinuesUntilNoResultWithoutReschedulingAssistant()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();
        session.Pause();
        var nextScheduledPresentationAt = session.NextPresentationAt;

        Assert.IsTrue(session.TryBeginPausedManualInfiniteReview(hasEligibleCard: true));
        session.CompletePresentation(ReviewOutcome.Good, hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsActive);
        Assert.IsTrue(session.IsManualInfiniteReview);
        Assert.IsTrue(session.CanPresent);
        Assert.AreEqual(nextScheduledPresentationAt, session.NextPresentationAt);
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(ReviewOutcome.NoResult, hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsManualInfiniteReview);
        Assert.IsFalse(session.IsContinuousReviewActive);
        Assert.IsFalse(session.IsActive);
        Assert.AreEqual(nextScheduledPresentationAt, session.NextPresentationAt);
    }

    [TestMethod]
    public void ManualSeries_RejectsStartWhenNoEligibleCardExists()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: 3);
        session.Start();

        Assert.IsFalse(session.TryBeginManualSeriesPresentation(hasEligibleCard: false));
        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
        Assert.IsTrue(session.CanPresentManually);
    }

    [TestMethod]
    public void ManualPresentation_RejectsAnotherRequestWhileOneIsOpen()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();

        Assert.IsTrue(session.TryBeginManualPresentation(hasEligibleCard: true));
        Assert.IsFalse(session.TryBeginManualPresentation(hasEligibleCard: true));
        Assert.IsTrue(session.IsManualPresentationInProgress);

        session.CompletePresentation(hasMoreEligibleCards: true);

        Assert.IsFalse(session.IsManualPresentationInProgress);
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void ManualPresentationWithoutEligibleCard_DoesNotStartPresentation()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();

        Assert.IsFalse(session.TryBeginManualPresentation(hasEligibleCard: false));
        Assert.IsFalse(session.IsManualPresentationInProgress);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
        Assert.IsTrue(session.CanPresentManually);
    }

    [TestMethod]
    public void QuestionsPerSeries_UsesPositiveInt64WithoutAnInt32Limit()
    {
        var session = new AssistantSession(
            timeProvider: new FakeTimeProvider(InitialTime),
            questionsPerSeries: long.MaxValue);
        session.Start();

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation(hasMoreEligibleCards: true);
        Assert.IsTrue(session.IsSeriesActive);
        Assert.AreEqual(1L, session.QuestionsPresentedInSeries);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => session.SetQuestionsPerSeries(0));
    }

    [TestMethod]
    public void TryBeginPresentation_WaitsForACardThatBecomesEligibleAfterTheInterval()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation();

        timeProvider.Advance(TimeSpan.FromMinutes(10));

        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: false));
        timeProvider.Advance(TimeSpan.FromMinutes(1));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
    }

    [TestMethod]
    public void TryBeginPresentation_AllowsAtMostOnePresentationAtATime()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();

        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: true));

        session.CompletePresentation();

        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: true));
    }

    [TestMethod]
    public void PauseAndRestart_WaitAFullIntervalBeforePresentingAgain()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation();

        session.Pause();
        Assert.IsFalse(session.IsActive);
        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: true));
        timeProvider.Advance(TimeSpan.FromHours(1));
        session.Start();

        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void SuspendAndResume_WaitAFullIntervalAfterSystemAvailabilityReturns()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            interval: TimeSpan.FromMinutes(10),
            timeProvider: timeProvider);

        session.Suspend();
        Assert.IsFalse(session.IsActive);
        timeProvider.Advance(TimeSpan.FromHours(1));
        session.Resume();

        Assert.IsTrue(session.IsActive);
        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromMinutes(10));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void TryBeginPresentation_WithoutAnEligibleCardDoesNotConsumeTheNextInterval()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();

        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: false));
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
    }

    [TestMethod]
    public void Close_PreventsAllFuturePresentations()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));
        session.Start();

        session.Close();

        Assert.IsFalse(session.IsActive);
        Assert.IsFalse(session.CanPresent);
        Assert.IsFalse(session.TryBeginPresentation(hasEligibleCard: true));
    }

    [TestMethod]
    public void SetInterval_ResetsTheCurrentWaitToTheNewInterval()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(timeProvider: timeProvider);
        session.Start();
        Assert.IsTrue(session.TryBeginPresentation(hasEligibleCard: true));
        session.CompletePresentation();
        timeProvider.Advance(TimeSpan.FromMinutes(5));

        session.SetInterval(TimeSpan.FromMinutes(2));

        Assert.IsFalse(session.CanPresent);
        timeProvider.Advance(TimeSpan.FromMinutes(2));
        Assert.IsTrue(session.CanPresent);
    }

    [TestMethod]
    public void Constructor_RejectsIntervalsOutsideTheSupportedRange()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new AssistantSession(interval: TimeSpan.FromSeconds(59), timeProvider: timeProvider));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => new AssistantSession(
                interval: TimeSpan.FromMinutes(AssistantSession.MaximumIntervalMinutes + 1L),
                timeProvider: timeProvider));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(120)]
    [DataRow(121)]
    [DataRow(AssistantSession.MaximumIntervalMinutes)]
    public void Constructor_AcceptsIntervalsWithoutBusinessMaximum(int intervalMinutes)
    {
        var session = new AssistantSession(
            interval: TimeSpan.FromMinutes(intervalMinutes),
            timeProvider: new FakeTimeProvider(InitialTime));

        Assert.IsFalse(session.CanPresent);
    }

    [TestMethod]
    public void CompletePresentation_RejectsCallsWhenNoPresentationIsOpen()
    {
        var session = new AssistantSession(timeProvider: new FakeTimeProvider(InitialTime));

        Assert.ThrowsExactly<InvalidOperationException>(session.CompletePresentation);
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow += amount;
    }
}
