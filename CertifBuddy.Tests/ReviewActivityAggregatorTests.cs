using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewActivityAggregatorTests
{
    [TestMethod]
    public void Aggregate_UsesLocalDateAndReturnsEveryDayInMondayFirstOrder()
    {
        var localTimeZone = TimeZoneInfo.CreateCustomTimeZone(
            "UTC+02",
            TimeSpan.FromHours(2),
            "UTC+02",
            "UTC+02");
        var events = new[]
        {
            CreateEvent("monday-a", Utc(2026, 10, 19, 8)),
            CreateEvent("monday-b", Utc(2026, 10, 19, 9)),
            CreateEvent("tuesday-local", Utc(2026, 10, 19, 22)),
            CreateEvent("sunday-local", Utc(2026, 10, 25, 21, 59)),
            CreateEvent("before", Utc(2026, 10, 18, 21, 59)),
            CreateEvent("after", Utc(2026, 10, 25, 22))
        };

        var days = ReviewActivityAggregator.Aggregate(
            events,
            new DateOnly(2026, 10, 19),
            new DateOnly(2026, 10, 25),
            localTimeZone);

        Assert.HasCount(7, days);
        Assert.AreEqual(new DateOnly(2026, 10, 19), days[0].Date);
        Assert.AreEqual(new DateOnly(2026, 10, 25), days[6].Date);
        CollectionAssert.AreEqual(
            new[] { 2, 1, 0, 0, 0, 0, 1 },
            days.Select(day => day.Reviews).ToArray());
        Assert.AreEqual(4, days.Sum(day => day.Reviews));
    }

    [TestMethod]
    public void Aggregate_RejectsInvalidRangesAndDuplicateEvents()
    {
        var date = new DateOnly(2026, 10, 19);

        Assert.ThrowsExactly<ArgumentException>(
            () => ReviewActivityAggregator.Aggregate(
                Array.Empty<ReviewEvent>(),
                date.AddDays(1),
                date,
                TimeZoneInfo.Utc));
        Assert.ThrowsExactly<InvalidDataException>(
            () => ReviewActivityAggregator.Aggregate(
                [
                    CreateEvent("duplicate", Utc(2026, 10, 19, 8)),
                    CreateEvent("duplicate", Utc(2026, 10, 19, 9))
                ],
                date,
                date,
                TimeZoneInfo.Utc));
    }

    private static ReviewEvent CreateEvent(string id, DateTimeOffset shownAt) =>
        new(id, "card", shownAt, null, null, 0, null, shownAt, null);

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);
}
