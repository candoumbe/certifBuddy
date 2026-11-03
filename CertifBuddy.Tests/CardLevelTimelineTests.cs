using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class CardLevelTimelineTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public void Aggregate_CarriesCountsAndMovesEachCardBetweenLevelsWithoutAccumulatingReviews()
    {
        var periods = CardLevelTimeline.Aggregate(
            [new("a", Start, 0, true), new("b", Start.AddDays(1), 0, false)],
            [Review("first", Start.AddDays(1), 0, 2), Review("second", Start.AddDays(3), 2, 0)],
            new(2026, 11, 1), new(2026, 11, 5), TimeZoneInfo.Utc, Start.AddDays(4));

        Assert.AreEqual(new PackageCardReviewDistribution(1, 0, 0, 0, 0, 0, 0), periods[0].Distribution);
        Assert.AreEqual(new PackageCardReviewDistribution(1, 0, 0, 1, 0, 0, 0), periods[1].Distribution);
        Assert.AreEqual(periods[1].Distribution, periods[2].Distribution);
        Assert.AreEqual(new PackageCardReviewDistribution(1, 1, 0, 0, 0, 0, 0), periods[3].Distribution);
        Assert.AreEqual(periods[3].Distribution, periods[4].Distribution);
        CollectionAssert.AreEqual(new[] { 1, 1, 1, 2, 2, 2, 2 }, periods[1].CumulativeCounts.ToArray());
    }

    [TestMethod]
    public void Aggregate_UsesHistoryBeforeRangeAndAppliesAssessmentOnAnswerDateInLocalTime()
    {
        var shown = Start.AddHours(13);
        var review = Review("review", shown, 0, 3) with { AnsweredAt = shown.AddHours(2) };
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC-2", TimeSpan.FromHours(-2), "UTC-2", "UTC-2");
        var periods = CardLevelTimeline.Aggregate(
            [new("a", Start, 3, true)], [review], new(2026, 11, 1), new(2026, 11, 3),
            zone, Start.AddDays(3));

        Assert.AreEqual(1, periods[0].Distribution.Level3,
            "The answer at 01:00 UTC belongs to the previous local day.");
        var narrowed = CardLevelTimeline.Aggregate(
            [new("a", Start, 3, true)], [review], new(2026, 11, 2), new(2026, 11, 3),
            zone, Start.AddDays(3));
        Assert.AreEqual(periods[1].Distribution, narrowed[0].Distribution);
    }

    [TestMethod]
    public void Aggregate_SeparatesPresentationFromAssessmentAndReconcilesManualLevelOnlyAtNow()
    {
        var review = Review("review", Start.AddDays(1), 0, 0) with { AnsweredAt = null, LevelAfter = null };
        var periods = CardLevelTimeline.Aggregate(
            [new("a", Start, 5, true)], [review], new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, Start.AddDays(2));

        Assert.AreEqual(1, periods[0].Distribution.Unseen);
        Assert.AreEqual(1, periods[1].Distribution.Level0);
        Assert.AreEqual(1, periods[2].Distribution.Level5OrAbove);
    }

    [TestMethod]
    public void Aggregate_GroupsUnboundedLevelsIntoTheFiveOrAboveCategory()
    {
        var periods = CardLevelTimeline.Aggregate(
            [new("a", Start, 8, true)],
            [Review("review", Start.AddDays(1), 5, 7)],
            new(2026, 11, 1),
            new(2026, 11, 3),
            TimeZoneInfo.Utc,
            Start.AddDays(2));

        Assert.AreEqual(1, periods[0].Distribution.Level5OrAbove);
        Assert.AreEqual(1, periods[1].Distribution.Level5OrAbove);
        Assert.AreEqual(1, periods[2].Distribution.Level5OrAbove);
        CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0, 0, 1 }, periods[2].CumulativeCounts.ToArray());
    }

    [TestMethod]
    public void Aggregate_EmptyAndFutureCardsDoNotInventHistoricalCards()
    {
        var periods = CardLevelTimeline.Aggregate(
            [new("a", Start.AddDays(5), 0, false)], [], new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, Start);
        Assert.IsTrue(periods.All(period => period.Distribution.Total == 0));
        var empty = CardLevelTimeline.Aggregate([], [], new(2026, 11, 1), new(2026, 11, 3),
            TimeZoneInfo.Utc, Start);
        Assert.HasCount(3, empty);
        Assert.IsTrue(empty.All(period => period.Distribution.Total == 0));
    }

    [TestMethod]
    public void Aggregate_RejectsInvalidCardLevelsAndDateRanges()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => CardLevelTimeline.Aggregate(
            [new("a", Start, -1, false)], [], new(2026, 11, 1), new(2026, 11, 3), TimeZoneInfo.Utc, Start));
        Assert.ThrowsExactly<ArgumentException>(() => CardLevelTimeline.Aggregate(
            [], [], new(2026, 11, 3), new(2026, 11, 1), TimeZoneInfo.Utc, Start));
    }

    [TestMethod]
    public void Aggregate_OneDayCountsAllLevelsInTheConfirmedBottomToTopOrder()
    {
        var cards = Enumerable.Range(0, 6)
            .Select(level => new CardLevelTimelineCard($"level-{level}", Start, level, true))
            .Append(new CardLevelTimelineCard("unseen", Start, 0, false)).ToArray();
        var periods = CardLevelTimeline.Aggregate(cards, [], new(2026, 11, 1), new(2026, 11, 1),
            TimeZoneInfo.Utc, Start);

        Assert.HasCount(1, periods);
        Assert.AreEqual(new PackageCardReviewDistribution(1, 1, 1, 1, 1, 1, 1), periods[0].Distribution);
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6, 7 }, periods[0].CumulativeCounts.ToArray());
    }

    [TestMethod]
    [DataRow(31)]
    [DataRow(181)]
    public void Aggregate_MatchesWeeklyAndMonthlyPresentationBoundaries(int days)
    {
        var from = new DateOnly(2026, 1, 1);
        var to = from.AddDays(days - 1);
        var expected = ReviewTimelineAggregator.Aggregate([], from, to, TimeZoneInfo.Utc);
        var actual = CardLevelTimeline.Aggregate([], [], from, to, TimeZoneInfo.Utc, Start);
        CollectionAssert.AreEqual(expected.Periods.Select(period => (period.StartDate, period.EndDate)).ToArray(),
            actual.Select(period => (period.StartDate, period.EndDate)).ToArray());
    }

    private static ReviewEvent Review(string id, DateTimeOffset shown, int before, int after) =>
        new(id, "a", shown, shown.AddMinutes(1), ReviewOutcome.Good, before, after, shown, shown.AddHours(1));
}
