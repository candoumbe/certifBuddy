using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CompanionCharacterStateMachineTests
{
    [TestMethod]
    public void NewCharacter_IsIdle()
    {
        var character = new CompanionCharacterStateMachine();

        Assert.AreEqual(CompanionCharacterState.Idle, character.State);
    }

    [TestMethod]
    public void QuestionState_RemainsVisibleAfterAnswerIsRevealed()
    {
        var character = new CompanionCharacterStateMachine();

        Assert.IsTrue(character.BeginQuestion("solicitation-1"));

        Assert.IsTrue(character.RevealAnswer("solicitation-1"));
        Assert.AreEqual(CompanionCharacterState.Question, character.State);
    }

    [TestMethod]
    [DataRow(ReviewOutcome.Again, CompanionCharacterState.NeedsReview)]
    [DataRow(ReviewOutcome.Hard, CompanionCharacterState.Difficult)]
    [DataRow(ReviewOutcome.Good, CompanionCharacterState.Correct)]
    [DataRow(ReviewOutcome.Easy, CompanionCharacterState.Easy)]
    public void CompletedSolicitation_DisplaysMatchingRecordedOutcome(
        ReviewOutcome outcome,
        CompanionCharacterState expectedState)
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        var completed = character.CompleteSolicitation("solicitation-1", outcome);

        Assert.IsTrue(completed);
        Assert.AreEqual(expectedState, character.State);
    }

    [TestMethod]
    [DataRow(ReviewOutcome.Passed)]
    [DataRow(ReviewOutcome.NoResult)]
    public void CompletedSolicitationWithoutAssessment_ReturnsToIdle(ReviewOutcome outcome)
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        var completed = character.CompleteSolicitation("solicitation-1", outcome);

        Assert.IsTrue(completed);
        Assert.AreEqual(CompanionCharacterState.Idle, character.State);
    }

    [TestMethod]
    public void CompletedSolicitationWithoutOutcome_ReturnsToIdle()
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        var completed = character.CompleteSolicitation("solicitation-1", null);

        Assert.IsTrue(completed);
        Assert.AreEqual(CompanionCharacterState.Idle, character.State);
    }

    [TestMethod]
    public void RepeatedOrMismatchedCompletion_DoesNotChangeCharacterState()
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        Assert.IsFalse(character.CompleteSolicitation("other-solicitation", ReviewOutcome.Easy));
        Assert.AreEqual(CompanionCharacterState.Question, character.State);

        Assert.IsTrue(character.CompleteSolicitation("solicitation-1", ReviewOutcome.Good));
        Assert.IsFalse(character.CompleteSolicitation("solicitation-1", ReviewOutcome.Easy));
        Assert.AreEqual(CompanionCharacterState.Correct, character.State);
    }

    [TestMethod]
    public void ActiveQuestion_PreventsAnotherQuestionFromReplacingIt()
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        var began = character.BeginQuestion("solicitation-2");

        Assert.IsFalse(began);
        Assert.AreEqual(CompanionCharacterState.Question, character.State);
        Assert.IsTrue(character.RevealAnswer("solicitation-1"));
    }

    [TestMethod]
    public void CompletedSolicitation_CannotBeStartedAgain()
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");
        character.CompleteSolicitation("solicitation-1", ReviewOutcome.Good);

        var beganAgain = character.BeginQuestion("solicitation-1");

        Assert.IsFalse(beganAgain);
        Assert.AreEqual(CompanionCharacterState.Correct, character.State);
    }

    [TestMethod]
    public void UnsupportedOutcome_DoesNotCompleteTheActiveSolicitation()
    {
        var character = new CompanionCharacterStateMachine();
        character.BeginQuestion("solicitation-1");

        Assert.Throws<ArgumentOutOfRangeException>(
            () => character.CompleteSolicitation("solicitation-1", (ReviewOutcome)int.MaxValue));

        Assert.AreEqual(CompanionCharacterState.Question, character.State);
        Assert.IsTrue(character.RevealAnswer("solicitation-1"));
    }
}
