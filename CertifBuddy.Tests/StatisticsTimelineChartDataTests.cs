using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsTimelineChartDataTests
{
    [TestMethod]
    public void Create_MapsRecordedCountsAndBuildsANonNegativeScale()
    {
        var timeline = new ReviewTimelineStatistics(
            ReviewTimelineGranularity.Weekly,
            [
                CreatePeriod(new DateOnly(2026, 10, 5), new DateOnly(2026, 10, 11), 0),
                CreatePeriod(new DateOnly(2026, 10, 12), new DateOnly(2026, 10, 18), 5)
            ]);

        var chart = StatisticsTimelineChartData.Create(timeline, "fr");

        Assert.AreEqual("Par semaine", chart.GranularityLabel);
        Assert.AreEqual(6, chart.AxisMaximum);
        Assert.AreEqual(3, chart.AxisMidpoint);
        CollectionAssert.AreEqual(
            new[] { 0, 5 },
            chart.Periods.Select(period => period.Presented).ToArray());
        Assert.IsTrue(chart.Periods.All(period => period.AxisMaximum == chart.AxisMaximum));
        Assert.AreEqual(
            "12 oct. – 18 oct., 5 Présentations",
            chart.Periods[1].AccessibleDescription);
    }

    [TestMethod]
    public void Create_UsesEnglishLabelsAndKeepsZeroPeriodsAtZero()
    {
        var timeline = new ReviewTimelineStatistics(
            ReviewTimelineGranularity.Daily,
            [CreatePeriod(new DateOnly(2026, 10, 19), new DateOnly(2026, 10, 19), 1)]);

        var chart = StatisticsTimelineChartData.Create(timeline, "en");

        Assert.AreEqual("By day", chart.GranularityLabel);
        Assert.AreEqual("10/19/2026", chart.Periods[0].PeriodLabel);
        Assert.AreEqual("10/19/2026, 1 Presentations", chart.Periods[0].AccessibleDescription);
        Assert.AreEqual(1, chart.Periods[0].Presented);
    }

    [TestMethod]
    public void Create_RejectsNegativePresentationCounts()
    {
        var timeline = new ReviewTimelineStatistics(
            ReviewTimelineGranularity.Daily,
            [CreatePeriod(new DateOnly(2026, 10, 19), new DateOnly(2026, 10, 19), -1)]);

        Assert.ThrowsExactly<InvalidDataException>(
            () => StatisticsTimelineChartData.Create(timeline, "en"));
    }

    private static ReviewTimelinePeriod CreatePeriod(
        DateOnly startDate,
        DateOnly endDate,
        int presented) =>
        new(startDate, endDate, presented, 0, 0, 0, 0, 0, 0, 0);
}
