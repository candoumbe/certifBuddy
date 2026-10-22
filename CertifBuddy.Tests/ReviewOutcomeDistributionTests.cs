using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewOutcomeDistributionTests
{
    [TestMethod]
    public void Aggregate_SumsTheFourSelfAssessmentOutcomesAndExcludesOtherResults()
    {
        var distribution = ReviewOutcomeDistributionAggregator.Aggregate(
        [
            CreatePeriod(again: 1, hard: 1, good: 2, easy: 2, passed: 3, noResult: 1, inProgress: 1),
            CreatePeriod(again: 1, hard: 2, good: 2, easy: 3, passed: 1, noResult: 2, inProgress: 0)
        ]);

        Assert.AreEqual(2, distribution.Again);
        Assert.AreEqual(3, distribution.Hard);
        Assert.AreEqual(4, distribution.Good);
        Assert.AreEqual(5, distribution.Easy);
        Assert.AreEqual(14L, distribution.Total);
    }

    [TestMethod]
    public void Aggregate_PreservesZeroForAnOutcomeThatDidNotOccur()
    {
        var distribution = ReviewOutcomeDistributionAggregator.Aggregate(
        [
            CreatePeriod(again: 2, hard: 0, good: 1, easy: 0)
        ]);

        Assert.AreEqual(2, distribution.Again);
        Assert.AreEqual(0, distribution.Hard);
        Assert.AreEqual(1, distribution.Good);
        Assert.AreEqual(0, distribution.Easy);
        Assert.AreEqual(3L, distribution.Total);
    }

    [TestMethod]
    public void Aggregate_ReturnsZeroTotalWhenHistoryContainsOnlyPassesAndNoResults()
    {
        var distribution = ReviewOutcomeDistributionAggregator.Aggregate(
        [
            CreatePeriod(again: 0, hard: 0, good: 0, easy: 0, passed: 2, noResult: 3)
        ]);

        Assert.AreEqual(0, distribution.Again);
        Assert.AreEqual(0, distribution.Hard);
        Assert.AreEqual(0, distribution.Good);
        Assert.AreEqual(0, distribution.Easy);
        Assert.AreEqual(0L, distribution.Total);
    }

    private static ReviewTimelinePeriod CreatePeriod(
        int again,
        int hard,
        int good,
        int easy,
        int passed = 0,
        int noResult = 0,
        int inProgress = 0)
    {
        return new ReviewTimelinePeriod(
            new DateOnly(2026, 10, 1),
            new DateOnly(2026, 10, 1),
            again + hard + good + easy + passed + noResult + inProgress,
            again,
            hard,
            good,
            easy,
            passed,
            noResult,
            inProgress);
    }
}
