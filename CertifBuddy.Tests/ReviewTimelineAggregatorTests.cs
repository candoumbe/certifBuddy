using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewTimelineAggregatorTests
{
    [TestMethod]
    [DataRow(1, ReviewTimelineGranularity.Daily)]
    [DataRow(30, ReviewTimelineGranularity.Daily)]
    [DataRow(31, ReviewTimelineGranularity.Weekly)]
    [DataRow(180, ReviewTimelineGranularity.Weekly)]
    [DataRow(181, ReviewTimelineGranularity.Monthly)]
    public void Aggregate_SelectsGranularityFromInclusiveCalendarDayCount(
        int dayCount,
        ReviewTimelineGranularity expectedGranularity)
    {
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = startDate.AddDays(dayCount - 1);

        var result = ReviewTimelineAggregator.Aggregate(
            Array.Empty<ReviewEvent>(),
            startDate,
            endDate,
            TimeZoneInfo.Utc);

        Assert.AreEqual(expectedGranularity, result.Granularity);
        Assert.IsNotEmpty(result.Periods);
    }

    [TestMethod]
    public void Aggregate_UsesMondayWeeksAndClipsPartialWeeksToSelectedDates()
    {
        var events = new[]
        {
            CreateEvent("before", Utc(2026, 10, 6, 23, 59)),
            CreateEvent("first-day", Utc(2026, 10, 7, 0)),
            CreateEvent("first-week-end", Utc(2026, 10, 11, 23, 59)),
            CreateEvent("monday", Utc(2026, 10, 12, 0)),
            CreateEvent("second-week-end", Utc(2026, 10, 18, 23, 59)),
            CreateEvent("last-monday", Utc(2026, 10, 19, 0)),
            CreateEvent("third-week-end", Utc(2026, 10, 25, 23, 59)),
            CreateEvent("fourth-monday", Utc(2026, 10, 26, 0)),
            CreateEvent("fourth-week-end", Utc(2026, 11, 1, 23, 59)),
            CreateEvent("final-monday", Utc(2026, 11, 2, 0)),
            CreateEvent("last-day", Utc(2026, 11, 6, 23, 59)),
            CreateEvent("after", Utc(2026, 11, 7, 0))
        };

        var result = ReviewTimelineAggregator.Aggregate(
            events,
            new DateOnly(2026, 10, 7),
            new DateOnly(2026, 11, 6),
            TimeZoneInfo.Utc);

        Assert.AreEqual(ReviewTimelineGranularity.Weekly, result.Granularity);
        Assert.HasCount(5, result.Periods);
        Assert.AreEqual(new DateOnly(2026, 10, 7), result.Periods[0].StartDate);
        Assert.AreEqual(new DateOnly(2026, 10, 11), result.Periods[0].EndDate);
        Assert.AreEqual(new DateOnly(2026, 10, 12), result.Periods[1].StartDate);
        Assert.AreEqual(new DateOnly(2026, 10, 18), result.Periods[1].EndDate);
        Assert.AreEqual(new DateOnly(2026, 10, 19), result.Periods[2].StartDate);
        Assert.AreEqual(new DateOnly(2026, 10, 25), result.Periods[2].EndDate);
        Assert.AreEqual(new DateOnly(2026, 10, 26), result.Periods[3].StartDate);
        Assert.AreEqual(new DateOnly(2026, 11, 1), result.Periods[3].EndDate);
        Assert.AreEqual(new DateOnly(2026, 11, 2), result.Periods[4].StartDate);
        Assert.AreEqual(new DateOnly(2026, 11, 6), result.Periods[4].EndDate);
        CollectionAssert.AreEqual(
            new[] { 2, 2, 2, 2, 2 },
            result.Periods.Select(period => period.Presented).ToArray());
        Assert.AreEqual(10, result.Periods.Sum(period => period.Presented));
    }

    [TestMethod]
    public void Aggregate_UsesCalendarMonthsAndClipsPartialMonths()
    {
        var events = new[]
        {
            CreateEvent("before", Utc(2026, 1, 19, 23, 59)),
            CreateEvent("first-day", Utc(2026, 1, 20, 0)),
            CreateEvent("january-end", Utc(2026, 1, 31, 23, 59)),
            CreateEvent("february-start", Utc(2026, 2, 1, 0)),
            CreateEvent("june-end", Utc(2026, 6, 30, 23, 59)),
            CreateEvent("july-start", Utc(2026, 7, 1, 0)),
            CreateEvent("last-day", Utc(2026, 7, 19, 23, 59)),
            CreateEvent("after", Utc(2026, 7, 20, 0))
        };

        var result = ReviewTimelineAggregator.Aggregate(
            events,
            new DateOnly(2026, 1, 20),
            new DateOnly(2026, 7, 19),
            TimeZoneInfo.Utc);

        Assert.AreEqual(ReviewTimelineGranularity.Monthly, result.Granularity);
        Assert.HasCount(7, result.Periods);
        Assert.AreEqual(new DateOnly(2026, 1, 20), result.Periods[0].StartDate);
        Assert.AreEqual(new DateOnly(2026, 1, 31), result.Periods[0].EndDate);
        Assert.AreEqual(new DateOnly(2026, 2, 1), result.Periods[1].StartDate);
        Assert.AreEqual(new DateOnly(2026, 2, 28), result.Periods[1].EndDate);
        Assert.AreEqual(new DateOnly(2026, 7, 1), result.Periods[6].StartDate);
        Assert.AreEqual(new DateOnly(2026, 7, 19), result.Periods[6].EndDate);
        CollectionAssert.AreEqual(
            new[] { 2, 1, 0, 0, 0, 1, 2 },
            result.Periods.Select(period => period.Presented).ToArray());
        Assert.AreEqual(6, result.Periods.Sum(period => period.Presented));
    }

    [TestMethod]
    public void Aggregate_CountsEveryOutcomeSeparatelyAndLeavesOpenReviewsUnclassified()
    {
        var events = new[]
        {
            CreateEvent("again", Utc(2026, 10, 19, 9), ReviewOutcome.Again),
            CreateEvent("hard", Utc(2026, 10, 19, 9), ReviewOutcome.Hard),
            CreateEvent("good", Utc(2026, 10, 19, 9), ReviewOutcome.Good),
            CreateEvent("easy", Utc(2026, 10, 19, 9), ReviewOutcome.Easy),
            CreateEvent("passed", Utc(2026, 10, 19, 9), ReviewOutcome.Passed),
            CreateEvent("no-result", Utc(2026, 10, 19, 9), ReviewOutcome.NoResult),
            CreateEvent("in-progress", Utc(2026, 10, 19, 9), null),
            CreateEvent("outside", Utc(2026, 10, 20, 0), ReviewOutcome.Good)
        };

        var result = ReviewTimelineAggregator.Aggregate(
            events,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 19),
            TimeZoneInfo.Utc);

        var period = Assert.ContainsSingle(result.Periods);
        Assert.AreEqual(7, period.Presented);
        Assert.AreEqual(1, period.Again);
        Assert.AreEqual(1, period.Hard);
        Assert.AreEqual(1, period.Good);
        Assert.AreEqual(1, period.Easy);
        Assert.AreEqual(1, period.Passed);
        Assert.AreEqual(1, period.NoResult);
        Assert.AreEqual(1, period.InProgress);
        Assert.AreEqual(
            period.Presented,
            period.Again + period.Hard + period.Good + period.Easy
                + period.Passed + period.NoResult + period.InProgress);
    }

    [TestMethod]
    public void Aggregate_UsesLocalDatesAcrossSpringDaylightSavingTransition()
    {
        var easternTime = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var events = new[]
        {
            CreateEvent("before-range", Utc(2026, 3, 8, 4, 59, 59)),
            CreateEvent("start-midnight", Utc(2026, 3, 8, 5)),
            CreateEvent("before-clock-change", Utc(2026, 3, 8, 6, 59, 59)),
            CreateEvent("after-clock-change", Utc(2026, 3, 8, 7)),
            CreateEvent("spring-day-end", Utc(2026, 3, 9, 3, 59, 59)),
            CreateEvent("next-day-start", Utc(2026, 3, 9, 4)),
            CreateEvent("next-day-end", Utc(2026, 3, 10, 3, 59, 59)),
            CreateEvent("after-range", Utc(2026, 3, 10, 4))
        };

        var result = ReviewTimelineAggregator.Aggregate(
            events,
            new DateOnly(2026, 3, 8),
            new DateOnly(2026, 3, 9),
            easternTime);

        Assert.AreEqual(4, result.Periods[0].Presented);
        Assert.AreEqual(2, result.Periods[1].Presented);
        Assert.AreEqual(6, result.Periods.Sum(period => period.Presented));
    }

    [TestMethod]
    public void Aggregate_CountsBothOccurrencesOfAnAmbiguousFallBackTimeOnce()
    {
        var easternTime = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var events = new[]
        {
            CreateEvent("before-local-day", Utc(2026, 11, 1, 3, 59, 59)),
            CreateEvent("first-one-thirty", Utc(2026, 11, 1, 5, 30)),
            CreateEvent("second-one-thirty", Utc(2026, 11, 1, 6, 30)),
            CreateEvent("local-day-end", Utc(2026, 11, 2, 4, 59, 59)),
            CreateEvent("next-local-day", Utc(2026, 11, 2, 5))
        };

        var result = ReviewTimelineAggregator.Aggregate(
            events,
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 11, 1),
            easternTime);

        Assert.AreEqual(3, Assert.ContainsSingle(result.Periods).Presented);
    }

    [TestMethod]
    public void Aggregate_ReturnsZeroFilledPeriodsWhenNoEventsMatch()
    {
        var result = ReviewTimelineAggregator.Aggregate(
            Array.Empty<ReviewEvent>(),
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 20),
            TimeZoneInfo.Utc);

        Assert.HasCount(2, result.Periods);
        CollectionAssert.AreEqual(
            new[]
            {
                new ReviewTimelinePeriod(
                    new DateOnly(2026, 10, 19),
                    new DateOnly(2026, 10, 19),
                    0, 0, 0, 0, 0, 0, 0, 0),
                new ReviewTimelinePeriod(
                    new DateOnly(2026, 10, 20),
                    new DateOnly(2026, 10, 20),
                    0, 0, 0, 0, 0, 0, 0, 0)
            },
            result.Periods.ToArray());
    }

    [TestMethod]
    public void Aggregate_RejectsInvalidDateRange()
    {
        var exception = Assert.ThrowsExactly<ArgumentException>(
            () => ReviewTimelineAggregator.Aggregate(
                Array.Empty<ReviewEvent>(),
                new DateOnly(2026, 10, 20),
                new DateOnly(2026, 10, 19),
                TimeZoneInfo.Utc));

        Assert.AreEqual("startDate", exception.ParamName);
    }

    [TestMethod]
    public void Aggregate_RejectsDuplicateEventIdsBeforeReturningResults()
    {
        var duplicateEvents = new[]
        {
            CreateEvent("same-id", Utc(2026, 10, 19, 9), ReviewOutcome.Good),
            CreateEvent("same-id", Utc(2026, 10, 19, 10), ReviewOutcome.Passed)
        };

        Assert.ThrowsExactly<InvalidDataException>(
            () => ReviewTimelineAggregator.Aggregate(
                duplicateEvents,
                new DateOnly(2026, 10, 19),
                new DateOnly(2026, 10, 19),
                TimeZoneInfo.Utc));
    }

    [TestMethod]
    public void Aggregate_RejectsUnknownOutcomesInsteadOfReturningPartialResults()
    {
        var events = new[]
        {
            CreateEvent("valid", Utc(2026, 10, 19, 9), ReviewOutcome.Good),
            CreateEvent("unknown", Utc(2026, 10, 19, 10), (ReviewOutcome)999)
        };

        Assert.ThrowsExactly<InvalidDataException>(
            () => ReviewTimelineAggregator.Aggregate(
                events,
                new DateOnly(2026, 10, 19),
                new DateOnly(2026, 10, 19),
                TimeZoneInfo.Utc));
    }

    [TestMethod]
    public void Aggregate_RejectsAnEventWithoutAnIdentifier()
    {
        var events = new[]
        {
            CreateEvent(" ", Utc(2026, 10, 19, 9), ReviewOutcome.Good)
        };

        Assert.ThrowsExactly<InvalidDataException>(
            () => ReviewTimelineAggregator.Aggregate(
                events,
                new DateOnly(2026, 10, 19),
                new DateOnly(2026, 10, 19),
                TimeZoneInfo.Utc));
    }

    [TestMethod]
    public void Aggregate_RejectsMissingEventsInsteadOfReturningPartialResults()
    {
        var events = new ReviewEvent[]
        {
            CreateEvent("valid", Utc(2026, 10, 19, 9), ReviewOutcome.Good),
            null!
        };

        Assert.ThrowsExactly<InvalidDataException>(
            () => ReviewTimelineAggregator.Aggregate(
                events,
                new DateOnly(2026, 10, 19),
                new DateOnly(2026, 10, 19),
                TimeZoneInfo.Utc));
    }

    private static ReviewEvent CreateEvent(
        string id,
        DateTimeOffset shownAt,
        ReviewOutcome? outcome = null)
    {
        return new ReviewEvent(
            id,
            Guid.NewGuid().ToString("D"),
            shownAt,
            outcome is null ? null : shownAt.AddMinutes(1),
            outcome,
            0,
            null,
            shownAt,
            null);
    }

    private static DateTimeOffset Utc(
        int year,
        int month,
        int day,
        int hour,
        int minute = 0,
        int second = 0)
    {
        return new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);
    }
}
