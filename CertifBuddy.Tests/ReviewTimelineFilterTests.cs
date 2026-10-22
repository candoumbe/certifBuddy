using CertifBuddy.Core;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class ReviewTimelineFilterTests
{
    [TestMethod]
    public void ForLastThirtyDays_UsesInclusiveLocalCalendarDates()
    {
        var today = new DateOnly(2026, 10, 21);

        var filter = ReviewTimelineFilter.ForLastThirtyDays(today);

        Assert.IsNull(filter.PackageId);
        Assert.AreEqual(new DateOnly(2026, 9, 22), filter.StartDate);
        Assert.AreEqual(today, filter.EndDate);
        Assert.AreEqual(30, filter.EndDate.DayNumber - filter.StartDate.DayNumber + 1);
    }

    [TestMethod]
    public void Validate_AcceptsSingleDayForGlobalAndPackageScopes()
    {
        var day = new DateOnly(2026, 10, 21);
        var globalFilter = new ReviewTimelineFilter(null, day, day);
        var packageFilter = new ReviewTimelineFilter("package-1", day, day);

        globalFilter.Validate();
        packageFilter.Validate();

        Assert.AreEqual(day, globalFilter.StartDate);
        Assert.AreEqual(day, packageFilter.EndDate);
        Assert.AreEqual("package-1", packageFilter.PackageId);
    }

    [TestMethod]
    public void Validate_RejectsReversedDateRange()
    {
        var filter = new ReviewTimelineFilter(
            null,
            new DateOnly(2026, 10, 22),
            new DateOnly(2026, 10, 21));

        var exception = Assert.ThrowsExactly<ArgumentException>(filter.Validate);

        Assert.AreEqual(nameof(ReviewTimelineFilter.StartDate), exception.ParamName);
    }

    [TestMethod]
    public void Validate_RejectsBlankPackageIdentifiers()
    {
        var filter = new ReviewTimelineFilter(
            " ",
            new DateOnly(2026, 10, 21),
            new DateOnly(2026, 10, 21));

        var exception = Assert.ThrowsExactly<ArgumentException>(filter.Validate);

        Assert.AreEqual(nameof(ReviewTimelineFilter.PackageId), exception.ParamName);
    }
}
