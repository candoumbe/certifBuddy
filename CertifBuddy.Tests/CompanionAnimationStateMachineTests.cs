using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionAnimationStateMachineTests
{
    [TestMethod]
    public void VisibilityAndAssistantState_SelectAppearSleepAndIdleInOrder()
    {
        var machine = new CompanionAnimationStateMachine();
        var requested = new List<string>();
        machine.AnimationRequested += requested.Add;
        machine.SetPaused(true);

        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);

        CollectionAssert.AreEqual(
            new[] { AvatarStoryboard.Appear, AvatarStoryboard.Sleep },
            requested);

        machine.SetPaused(false);

        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);
    }

    [TestMethod]
    public void HigherPriorityStateInterruptsLowerPriorityAndStaleCompletionIsIgnored()
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(false);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        machine.SetMoving(true);
        machine.SetQuestionDisplayed(true);

        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Move);
        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);

        machine.SetReviewState(CompanionCharacterState.Correct);

        Assert.AreEqual(AvatarStoryboard.Celebrate, machine.CurrentAnimationId);
    }

    [TestMethod]
    public void QuestionAndInvitationRequestsAreOneShotAndDoNotOutliveTheirTrigger()
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(false);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        machine.SetInvitationDisplayed(true);

        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Request);
        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);

        machine.SetInvitationDisplayed(false);
        machine.SetQuestionDisplayed(true);
        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.SetQuestionDisplayed(false);
        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);
    }

    [TestMethod]
    public void HidingHasPriorityAndHidesOnlyAfterDisappearCompletes()
    {
        var machine = new CompanionAnimationStateMachine();
        var wasHidden = false;
        machine.CompanionHidden += () => wasHidden = true;
        machine.SetPaused(false);
        machine.SetVisible(true);
        machine.SetQuestionDisplayed(true);

        machine.SetVisible(false);

        Assert.AreEqual(AvatarStoryboard.Disappear, machine.CurrentAnimationId);
        Assert.IsTrue(machine.IsVisible);
        Assert.IsFalse(wasHidden);

        machine.AnimationCompleted(AvatarStoryboard.Disappear);

        Assert.IsFalse(machine.IsVisible);
        Assert.IsTrue(wasHidden);
        Assert.IsNull(machine.CurrentAnimationId);
    }

    [TestMethod]
    public void PausingInterruptsAndDoesNotReplayAnExpiredReactionOnResume()
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        machine.SetPaused(false);
        machine.SetReviewState(CompanionCharacterState.Correct);

        machine.SetPaused(true);
        Assert.AreEqual(AvatarStoryboard.Sleep, machine.CurrentAnimationId);

        machine.SetPaused(false);

        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);
    }

    [TestMethod]
    public void PausedCompanion_PlaysQuestionAndOutcomeAnimationsThenReturnsToSleep()
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(true);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);

        machine.SetQuestionDisplayed(true);
        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Request);
        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);

        machine.SetQuestionDisplayed(false);
        machine.SetReviewState(CompanionCharacterState.Correct);
        Assert.AreEqual(AvatarStoryboard.Celebrate, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Celebrate);

        Assert.AreEqual(AvatarStoryboard.Sleep, machine.CurrentAnimationId);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void PausedCompanion_StaysAwakeWhileBubbleIsVisible(bool isQuestion)
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(true);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        Action<bool> setDisplayed = isQuestion ? machine.SetQuestionDisplayed : machine.SetInvitationDisplayed;

        for (var opening = 0; opening < 2; opening++)
        {
            setDisplayed(true);
            Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
            machine.AnimationCompleted(AvatarStoryboard.Request);
            Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);

            setDisplayed(false);
            Assert.AreEqual(AvatarStoryboard.Sleep, machine.CurrentAnimationId);
        }
    }

    [TestMethod]
    public void PausedInfiniteReview_StaysAwakeBetweenQuestionsAndSleepsWhenReviewEnds()
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(true);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        Assert.AreEqual(AvatarStoryboard.Sleep, machine.CurrentAnimationId);

        machine.SetContinuousReviewActive(true);
        machine.SetQuestionDisplayed(true);
        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Request);
        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);

        machine.SetQuestionDisplayed(false);
        machine.SetReviewState(CompanionCharacterState.Correct);
        Assert.AreEqual(AvatarStoryboard.Celebrate, machine.CurrentAnimationId);
        machine.AnimationCompleted(AvatarStoryboard.Celebrate);
        Assert.AreEqual(AvatarStoryboard.Idle, machine.CurrentAnimationId);

        machine.SetQuestionDisplayed(true);
        Assert.AreEqual(AvatarStoryboard.Request, machine.CurrentAnimationId);
        machine.SetQuestionDisplayed(false);
        machine.SetReviewState(CompanionCharacterState.Idle);
        machine.SetContinuousReviewActive(false);

        Assert.AreEqual(AvatarStoryboard.Sleep, machine.CurrentAnimationId);
    }

    [TestMethod]
    [DataRow(CompanionCharacterState.Idle, null)]
    [DataRow(CompanionCharacterState.Question, null)]
    [DataRow(CompanionCharacterState.NeedsReview, AvatarStoryboard.Think)]
    [DataRow(CompanionCharacterState.Difficult, AvatarStoryboard.Think)]
    [DataRow(CompanionCharacterState.Correct, AvatarStoryboard.Celebrate)]
    [DataRow(CompanionCharacterState.Easy, AvatarStoryboard.Celebrate)]
    public void ReviewState_SelectsOnlyRecordedOutcomeReactions(
        CompanionCharacterState state,
        string? expectedAnimation)
    {
        var machine = new CompanionAnimationStateMachine();
        machine.SetPaused(false);
        machine.SetVisible(true);
        machine.AnimationCompleted(AvatarStoryboard.Appear);
        machine.SetReviewState(state);

        Assert.AreEqual(expectedAnimation ?? AvatarStoryboard.Idle, machine.CurrentAnimationId);
    }
}
