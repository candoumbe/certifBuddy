using System.Globalization;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewSchedulerTests
{
    private static readonly DateTimeOffset FinalizedAt =
        new(2026, 10, 19, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void CalculateNextState_AgainResetsLevelAndSetsTwoMinuteDeadline()
    {
        var state = State(level: 4);

        var next = ReviewScheduler.CalculateNextState(state, ReviewOutcome.Again, FinalizedAt);

        Assert.AreEqual(0, next.Level);
        Assert.AreEqual(FinalizedAt.AddMinutes(2), next.DueAt);
        Assert.AreEqual(FinalizedAt, next.LastReviewedAt);
    }

    [TestMethod]
    public void CalculateNextState_HardKeepsLevelAndSetsEightMinuteDeadline()
    {
        var state = State(level: 3);

        var next = ReviewScheduler.CalculateNextState(state, ReviewOutcome.Hard, FinalizedAt);

        Assert.AreEqual(3, next.Level);
        Assert.AreEqual(FinalizedAt.AddMinutes(8), next.DueAt);
        Assert.AreEqual(FinalizedAt, next.LastReviewedAt);
    }

    [TestMethod]
    [DataRow(0, 1, 1)]
    [DataRow(1, 2, 4)]
    [DataRow(2, 3, 24)]
    [DataRow(3, 4, 72)]
    [DataRow(4, 5, 168)]
    [DataRow(5, 5, 168)]
    public void CalculateNextState_GoodAdvancesOneLevelAndUsesLevelInterval(
        int currentLevel,
        int expectedLevel,
        int expectedHours)
    {
        var next = ReviewScheduler.CalculateNextState(
            State(level: currentLevel),
            ReviewOutcome.Good,
            FinalizedAt);

        Assert.AreEqual(expectedLevel, next.Level);
        Assert.AreEqual(FinalizedAt.AddHours(expectedHours), next.DueAt);
        Assert.AreEqual(FinalizedAt, next.LastReviewedAt);
    }

    [TestMethod]
    [DataRow(0, 2, 4)]
    [DataRow(1, 3, 24)]
    [DataRow(2, 4, 72)]
    [DataRow(3, 5, 168)]
    [DataRow(4, 5, 168)]
    [DataRow(5, 5, 168)]
    public void CalculateNextState_EasyAdvancesTwoLevelsAndCapsAtFive(
        int currentLevel,
        int expectedLevel,
        int expectedHours)
    {
        var next = ReviewScheduler.CalculateNextState(
            State(level: currentLevel),
            ReviewOutcome.Easy,
            FinalizedAt);

        Assert.AreEqual(expectedLevel, next.Level);
        Assert.AreEqual(FinalizedAt.AddHours(expectedHours), next.DueAt);
        Assert.AreEqual(FinalizedAt, next.LastReviewedAt);
    }

    [TestMethod]
    [DataRow(0, ReviewOutcome.Again, 2)]
    [DataRow(5, ReviewOutcome.Hard, 8)]
    [DataRow(0, ReviewOutcome.Good, 60)]
    [DataRow(0, ReviewOutcome.Easy, 240)]
    [DataRow(4, ReviewOutcome.Good, 10080)]
    [DataRow(4, ReviewOutcome.Easy, 10080)]
    public void GetNextReviewDelay_ReturnsIntervalForCurrentLevelAndOutcome(
        int currentLevel,
        ReviewOutcome outcome,
        int expectedMinutes)
    {
        var delay = ReviewScheduler.GetNextReviewDelay(currentLevel, outcome);

        Assert.AreEqual(TimeSpan.FromMinutes(expectedMinutes), delay);
    }

    [TestMethod]
    [DataRow(ReviewOutcome.Passed)]
    [DataRow(ReviewOutcome.NoResult)]
    public void CalculateNextState_PassAndNoResultPreserveState(ReviewOutcome outcome)
    {
        var state = State(level: 3);

        var next = ReviewScheduler.CalculateNextState(state, outcome, FinalizedAt);

        Assert.AreEqual(state, next);
    }

    [TestMethod]
    public void CalculateNextState_RejectsInvalidLevelAndOutcome()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => ReviewScheduler.CalculateNextState(
                State(level: -1),
                ReviewOutcome.Good,
                FinalizedAt));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => ReviewScheduler.CalculateNextState(
                State(level: 6),
                ReviewOutcome.Good,
                FinalizedAt));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(
            () => ReviewScheduler.CalculateNextState(
                State(level: 0),
                (ReviewOutcome)999,
                FinalizedAt));
    }

    [TestMethod]
    public void CalculateNextState_RejectsNullState()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => ReviewScheduler.CalculateNextState(null!, ReviewOutcome.Good, FinalizedAt));
    }

    [TestMethod]
    public void SelectNextCard_ExcludesFutureCardsAndIncludesDueBoundary()
    {
        var dueEarlier = State("card-earlier", level: 1, dueAt: FinalizedAt.AddMinutes(-1), reviewedAt: FinalizedAt.AddHours(-1));
        var dueNow = State("card-now", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt.AddHours(-1));
        var future = State("card-future", level: 1, dueAt: FinalizedAt.AddTicks(1), reviewedAt: FinalizedAt);

        var next = ReviewScheduler.SelectNextCard([future, dueNow, dueEarlier], FinalizedAt);
        var onlyFuture = ReviewScheduler.SelectNextCard([future], FinalizedAt);

        Assert.AreEqual(dueEarlier, next);
        Assert.IsNull(onlyFuture);
    }

    [TestMethod]
    public void SelectNextCard_UnreviewedCardIsEligibleEvenWhenItsDueTimestampIsLater()
    {
        var unseen = State("unseen", level: 0, dueAt: FinalizedAt.AddDays(1), reviewedAt: null);

        var next = ReviewScheduler.SelectNextCard([unseen], FinalizedAt);

        Assert.AreEqual(unseen, next);
    }

    [TestMethod]
    public void SelectNextCard_UsesOldestDeadlineThenOrdinalCardId()
    {
        var later = State("card-b", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt.AddHours(-1));
        var earlier = State("card-c", level: 1, dueAt: FinalizedAt.AddMinutes(-1), reviewedAt: FinalizedAt.AddHours(-1));
        var tiedOrdinalFirst = State("card-a", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt.AddHours(-1));

        Assert.AreEqual(
            earlier,
            ReviewScheduler.SelectNextCard([later, tiedOrdinalFirst, earlier], FinalizedAt));
        Assert.AreEqual(
            tiedOrdinalFirst,
            ReviewScheduler.SelectNextCard([later, tiedOrdinalFirst], FinalizedAt));
    }

    [TestMethod]
    public void SelectNextCard_UsesOrdinalOrderRegardlessOfCurrentCulture()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var ordinalFirst = State("card-z", level: 1, reviewedAt: FinalizedAt);
            var cultureFirst = State("card-\u00e4", level: 1, reviewedAt: FinalizedAt);

            Assert.AreEqual(
                ordinalFirst,
                ReviewScheduler.SelectNextCard([cultureFirst, ordinalFirst], FinalizedAt));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [TestMethod]
    public void SelectNextCard_AvoidsLastCardWhenAnotherIsEligible()
    {
        var lastCard = State("card-a", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt);
        var otherCard = State("card-b", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt);

        Assert.AreEqual(
            otherCard,
            ReviewScheduler.SelectNextCard([lastCard, otherCard], FinalizedAt, "card-a"));
        Assert.AreEqual(
            lastCard,
            ReviewScheduler.SelectNextCard([lastCard], FinalizedAt, "card-a"));
    }

    [TestMethod]
    public void SelectNextCard_ExcludesPresentedCardsEvenWhenTheyBecomeEligibleAgain()
    {
        var presented = State("card-a", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt);
        var other = State("card-b", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt);
        var excluded = new HashSet<string>(StringComparer.Ordinal) { presented.CardId };

        var next = ReviewScheduler.SelectNextCard(
            [presented, other],
            FinalizedAt,
            excludedCardIds: excluded);

        Assert.AreEqual(other, next);
    }

    [TestMethod]
    public void SelectNextCard_ReturnsNullWhenAllEligibleCardsHaveBeenPresented()
    {
        var states = new[]
        {
            State("card-a", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt),
            State("card-b", level: 1, dueAt: FinalizedAt, reviewedAt: FinalizedAt)
        };
        var excluded = new HashSet<string>(states.Select(state => state.CardId), StringComparer.Ordinal);

        var next = ReviewScheduler.SelectNextCard(
            states,
            FinalizedAt,
            excludedCardIds: excluded);

        Assert.IsNull(next);
    }

    [TestMethod]
    public void SelectNextCard_ReturnsNullWhenNoCardsAreEligible()
    {
        Assert.IsNull(ReviewScheduler.SelectNextCard([], FinalizedAt));
    }

    [TestMethod]
    public void SelectNextCard_RejectsNullReviewStates()
    {
        Assert.ThrowsExactly<ArgumentNullException>(
            () => ReviewScheduler.SelectNextCard(null!, FinalizedAt));
    }

    private static CardReviewState State(
        string cardId = "card",
        int level = 0,
        DateTimeOffset? dueAt = null,
        DateTimeOffset? reviewedAt = null)
    {
        return new CardReviewState(
            cardId,
            level,
            dueAt ?? FinalizedAt,
            reviewedAt);
    }
}
