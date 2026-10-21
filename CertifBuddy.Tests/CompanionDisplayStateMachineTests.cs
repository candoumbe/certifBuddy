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
    public void ActiveQuestionCannotBeHiddenAndFinishesNormally()
    {
        var display = new CompanionDisplayStateMachine();
        display.TryHide();

        display.BeginQuestion();

        Assert.AreEqual(CompanionDisplayState.Question, display.State);
        Assert.IsFalse(display.IsHidden);
        Assert.IsFalse(display.TryHide());
        Assert.AreEqual(CompanionDisplayState.Question, display.State);

        display.CompleteQuestion();

        Assert.AreEqual(CompanionDisplayState.Visible, display.State);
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
    public void HideAndInvitationTransitionsDoNotStartQuestions()
    {
        var display = new CompanionDisplayStateMachine();
        var states = new List<CompanionDisplayState>();
        display.StateChanged += states.Add;

        display.TryHide();
        display.ShowInvitation();
        display.DismissInvitation();

        CollectionAssert.AreEqual(
            new[]
            {
                CompanionDisplayState.Hidden,
                CompanionDisplayState.Invitation,
                CompanionDisplayState.Visible
            },
            states);
        Assert.IsFalse(display.IsQuestionDisplayed);
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = utcNow;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan amount) => _utcNow += amount;
    }
}
