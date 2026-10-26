using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class DailyReviewScheduleTests
{
    [TestMethod]
    public void Validate_SortsAndCopiesSlotsWithoutChangingTheirCounts()
    {
        DailyReviewSlot[] slots = [new(new TimeOnly(23, 59), long.MaxValue), new(new TimeOnly(0, 0), 1)];
        var result = DailyReviewSchedule.Validate(slots, true);
        CollectionAssert.AreEqual(new[] { slots[1], slots[0] }, result);
        Assert.AreNotSame(slots, result);
        Assert.IsEmpty(DailyReviewSchedule.Validate([], false));
    }

    [TestMethod]
    public void Validate_RejectsEmptyEnabledSchedulesDuplicatesAndInvalidCounts()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => DailyReviewSchedule.Validate(null!, true));
        DailyReviewSlot[][] invalid =
        [
            [],
            [null!],
            [new(new TimeOnly(9, 0), -1)],
            [new(new TimeOnly(9, 0), 0)],
            [new(new TimeOnly(9, 0, 1), 1)],
            [new(new TimeOnly(9, 0), 1), new(new TimeOnly(9, 0), 2)]
        ];
        foreach (var slots in invalid)
        {
            Assert.ThrowsExactly<ArgumentException>(() => DailyReviewSchedule.Validate(slots, true));
        }
    }

    [TestMethod]
    public void Next_UsesLocalTimeAndRollsOverToTheNextDay()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2");
        DailyReviewSlot[] slots = [new(new TimeOnly(0, 0), 3), new(new TimeOnly(23, 59), 5)];
        var now = new DateTimeOffset(2026, 10, 20, 21, 59, 0, TimeSpan.Zero);
        var next = DailyReviewSchedule.Next(slots, now, zone);

        Assert.AreEqual(new DateTimeOffset(2026, 10, 20, 22, 0, 0, TimeSpan.Zero), next.At);
        Assert.AreEqual(3L, next.Questions);
    }

    [TestMethod]
    public void Next_SkipsNonexistentSpringTimeAndDoesNotRepeatAmbiguousFallTime()
    {
        var daylight = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2020, 1, 1), new DateTime(2030, 12, 31), TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 5, DayOfWeek.Sunday),
            TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 3, 0, 0), 10, 5, DayOfWeek.Sunday));
        var zone = TimeZoneInfo.CreateCustomTimeZone("Schedule test zone", TimeSpan.FromHours(1),
            "Schedule test zone", "Standard", "Daylight", [daylight]);
        DailyReviewSlot[] slots = [new(new TimeOnly(2, 30), 4)];
        var spring = DailyReviewSchedule.Next(slots,
            new DateTimeOffset(2026, 3, 29, 0, 0, 0, TimeSpan.Zero), zone);
        Assert.AreEqual(new DateTimeOffset(2026, 3, 30, 0, 30, 0, TimeSpan.Zero), spring.At);
        var firstFall = DailyReviewSchedule.Next(slots,
            new DateTimeOffset(2026, 10, 25, 0, 0, 0, TimeSpan.Zero), zone);
        Assert.AreEqual(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), firstFall.At);
        var afterFirstFall = DailyReviewSchedule.Next(slots, firstFall.At, zone);
        Assert.AreEqual(new DateTimeOffset(2026, 10, 26, 1, 30, 0, TimeSpan.Zero), afterFirstFall.At);
    }
}
