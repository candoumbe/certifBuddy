using CertifBuddy.Core;
using CertifBuddy.Desktop;
using System.Windows.Media;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class StatisticsActivityHeatmapDataTests
{
    [TestMethod]
    public void Create_Builds52MondayFirstWeeksAndColorsByRelativeActivity()
    {
        var today = new DateOnly(2026, 10, 21);
        var firstDate = new DateOnly(2025, 10, 27);
        var data = StatisticsActivityHeatmapData.Create(
            [
                CreateEvent("first", firstDate),
                CreateEvent("today-a", today),
                CreateEvent("today-b", today),
                CreateEvent("outside", firstDate.AddDays(-1))
            ],
            today,
            TimeZoneInfo.Utc,
            "en",
            MagellanColorScheme.Light);
        var days = data.Weeks.SelectMany(week => week.Days).ToArray();

        Assert.HasCount(52, data.Weeks);
        Assert.IsTrue(data.Weeks.All(week => week.Days.Count == 7));
        Assert.HasCount(364, days);
        Assert.AreEqual(DayOfWeek.Monday, days[0].Date.DayOfWeek);
        Assert.AreEqual(new DateOnly(2025, 10, 27), days[0].Date);
        Assert.AreEqual(new DateOnly(2026, 10, 25), days[^1].Date);
        Assert.AreEqual(1, days[0].Reviews);
        Assert.AreEqual(2, days.Single(day => day.Date == today).Reviews);
        Assert.AreEqual(
            Color.FromRgb(74, 133, 246),
            ((SolidColorBrush)days[0].Fill).Color);
        Assert.AreEqual(
            Color.FromRgb(238, 243, 248),
            ((SolidColorBrush)days[1].Fill).Color);
        Assert.AreEqual(
            Color.FromRgb(0, 0, 130),
            ((SolidColorBrush)days.Single(day => day.Date == today).Fill).Color);
        Assert.AreEqual("10/21/2026: 2 reviews", days.Single(day => day.Date == today).AccessibleDescription);
    }

    [TestMethod]
    public void Create_UsesTheDarkActivityScaleForTheDarkScheme()
    {
        var today = new DateOnly(2026, 10, 21);
        var data = StatisticsActivityHeatmapData.Create(
            [CreateEvent("today", today)],
            today,
            TimeZoneInfo.Utc,
            "en",
            MagellanColorScheme.Dark);
        var days = data.Weeks.SelectMany(week => week.Days).ToArray();

        Assert.AreEqual(Color.FromRgb(0x1A, 0x1A, 0x2E), ((SolidColorBrush)days[0].Fill).Color);
        Assert.AreEqual(
            Color.FromRgb(0xA8, 0xB6, 0xFF),
            ((SolidColorBrush)days.Single(day => day.Date == today).Fill).Color);
    }

    private static ReviewEvent CreateEvent(string id, DateOnly date)
    {
        var shownAt = new DateTimeOffset(
            date.Year,
            date.Month,
            date.Day,
            12,
            0,
            0,
            TimeSpan.Zero);
        return new ReviewEvent(id, "card", shownAt, null, null, 0, null, shownAt, null);
    }
}
