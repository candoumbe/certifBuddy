using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionDisplayStateMachineTests
{
    private static readonly DateTimeOffset InitialTime =
        new(2026, 10, 20, 9, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void HideAndShow_OnlyChangeDisplayState()
    {
        var display = new CompanionDisplayStateMachine();

        Assert.IsTrue(display.TryHide());
        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);
        Assert.IsTrue(display.IsHidden);

        display.Show();

        Assert.AreEqual(CompanionDisplayState.Visible, display.State);
        Assert.IsFalse(display.IsHidden);
    }

    [TestMethod]
    public void HidingDoesNotDisableOrResetTheReviewSchedule()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            interval: TimeSpan.FromMinutes(5),
            timeProvider: timeProvider);
        var display = new CompanionDisplayStateMachine();
        timeProvider.Advance(TimeSpan.FromMinutes(4));

        Assert.IsTrue(display.TryHide());
        Assert.IsTrue(session.IsActive);
        Assert.IsFalse(session.CanPresent);

        timeProvider.Advance(TimeSpan.FromMinutes(1));

        Assert.IsTrue(session.CanPresent);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
    }

    [TestMethod]
    public void InvitationDoesNotStartOrCompleteAScheduledPresentation()
    {
        var timeProvider = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            interval: TimeSpan.FromMinutes(5),
            timeProvider: timeProvider,
            questionsPerSeries: 3);
        var display = new CompanionDisplayStateMachine();
        timeProvider.Advance(TimeSpan.FromMinutes(5));
        display.TryHide();

        Assert.IsTrue(display.TryShowInvitation());

        Assert.IsTrue(session.CanPresent);
        Assert.IsFalse(session.IsSeriesActive);
        Assert.AreEqual(0L, session.QuestionsPresentedInSeries);
    }

    [TestMethod]
    public void ActiveQuestionCanBeHiddenAndStaysHiddenWhenItFinishes()
    {
        var display = new CompanionDisplayStateMachine();
        display.TryHide();

        display.BeginQuestion();

        Assert.AreEqual(CompanionDisplayState.Question, display.State);
        Assert.IsFalse(display.IsHidden);
        Assert.IsTrue(display.TryHide());
        Assert.IsTrue(display.IsHidden);
        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);

        display.CompleteQuestion();

        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);
        Assert.IsFalse(display.IsQuestionDisplayed);
    }

    [TestMethod]
    public void HidingAnAlreadyHiddenCompanionDoesNotChangeState()
    {
        var display = new CompanionDisplayStateMachine();
        Assert.IsTrue(display.TryHide());
        var changes = 0;
        display.StateChanged += _ => changes++;

        Assert.IsFalse(display.TryHide());
        Assert.IsTrue(display.IsHidden);
        Assert.AreEqual(0, changes);
    }

    [TestMethod]
    public void CountdownUsesSessionClockAndNeverBecomesNegative()
    {
        var clock = new FakeTimeProvider(InitialTime);
        var session = new AssistantSession(
            initiallyActive: true,
            interval: TimeSpan.FromMinutes(5),
            timeProvider: clock);

        Assert.AreEqual(TimeSpan.FromMinutes(5), session.TimeUntilNextPresentation);
        clock.Advance(TimeSpan.FromSeconds(299));
        Assert.AreEqual(TimeSpan.FromSeconds(1), session.TimeUntilNextPresentation);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, session.TimeUntilNextPresentation);
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.AreEqual(TimeSpan.Zero, session.TimeUntilNextPresentation);
    }

    [TestMethod]
    public void PauseAndHiddenStateRemainIndependent()
    {
        var display = new CompanionDisplayStateMachine();

        display.TryHide();
        display.SetPaused(true);

        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);
        Assert.IsTrue(display.IsPaused);

        display.Show();

        Assert.AreEqual(CompanionDisplayState.Paused, display.State);
        Assert.IsFalse(display.IsHidden);

        display.SetPaused(false);

        Assert.AreEqual(CompanionDisplayState.Visible, display.State);
    }

    [TestMethod]
    public void HideAndInvitationTransitionsDoNotStartQuestionsOrRevealCompanion()
    {
        var display = new CompanionDisplayStateMachine();
        var states = new List<CompanionDisplayState>();
        display.StateChanged += states.Add;

        display.TryHide();
        Assert.IsTrue(display.TryShowInvitation());
        display.DismissInvitation();

        CollectionAssert.AreEqual(
            new[]
            {
                CompanionDisplayState.Hidden,
                CompanionDisplayState.Invitation,
                CompanionDisplayState.Hidden
            },
            states);
        Assert.IsTrue(display.IsHidden);
        Assert.IsFalse(display.IsQuestionDisplayed);
    }

    [TestMethod]
    public void Invitation_KeepsCompanionHiddenUntilTheQuestionIsAccepted()
    {
        var display = new CompanionDisplayStateMachine();

        Assert.IsTrue(display.TryHide());
        Assert.IsTrue(display.TryShowInvitation());

        Assert.AreEqual(CompanionDisplayState.Invitation, display.State);
        Assert.IsTrue(display.IsHidden);
        Assert.IsTrue(display.IsInvitationDisplayed);
        Assert.IsFalse(display.IsQuestionDisplayed);

        display.DismissInvitation();

        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);
        Assert.IsTrue(display.IsHidden);
        Assert.IsFalse(display.IsInvitationDisplayed);
        Assert.IsFalse(display.IsQuestionDisplayed);
    }

    [TestMethod]
    public void Invitation_IsSingleAndCannotBeShownWhenVisiblePausedOrQuestionIsOpen()
    {
        var display = new CompanionDisplayStateMachine();
        var stateChanges = 0;
        display.StateChanged += _ => stateChanges++;

        Assert.IsFalse(display.TryShowInvitation());
        Assert.IsTrue(display.TryHide());
        Assert.IsTrue(display.TryShowInvitation());
        Assert.IsTrue(display.TryShowInvitation());
        Assert.AreEqual(2, stateChanges);
        Assert.IsTrue(display.IsInvitationDisplayed);

        display.SetPaused(true);

        Assert.IsFalse(display.IsInvitationDisplayed);
        Assert.IsFalse(display.TryShowInvitation());
        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);

        display.SetPaused(false);
        display.BeginQuestion();
        Assert.IsFalse(display.TryShowInvitation());
        Assert.IsTrue(display.IsQuestionDisplayed);
    }

    [TestMethod]
    public void PausingDismissesAnInvitationWithoutUnhidingTheCompanion()
    {
        var display = new CompanionDisplayStateMachine();
        display.TryHide();
        display.TryShowInvitation();

        display.SetPaused(true);
        display.SetPaused(false);

        Assert.AreEqual(CompanionDisplayState.Hidden, display.State);
        Assert.IsTrue(display.IsHidden);
        Assert.IsFalse(display.IsInvitationDisplayed);
        Assert.IsFalse(display.IsQuestionDisplayed);
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow += amount;
    }
}
