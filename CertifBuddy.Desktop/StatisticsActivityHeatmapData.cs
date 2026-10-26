using System.Globalization;
using System.Windows.Media;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal sealed record StatisticsActivityHeatmapData(
    IReadOnlyList<StatisticsActivityWeek> Weeks)
{
    private const int WeekCount = 52;
    private static readonly Brush[] ActivityBrushes =
    [
        new SolidColorBrush(Color.FromRgb(235, 237, 240)),
        new SolidColorBrush(Color.FromRgb(155, 233, 168)),
        new SolidColorBrush(Color.FromRgb(64, 196, 99)),
        new SolidColorBrush(Color.FromRgb(48, 161, 78)),
        new SolidColorBrush(Color.FromRgb(33, 110, 57))
    ];

    public static StatisticsActivityHeatmapData Create(
        IEnumerable<ReviewEvent> events,
        DateOnly today,
        TimeZoneInfo localTimeZone,
        string language)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(localTimeZone);
        ArgumentNullException.ThrowIfNull(language);

        var culture = language switch
        {
            "fr" => CultureInfo.GetCultureInfo("fr-FR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => throw new ArgumentOutOfRangeException(nameof(language))
        };
        var currentWeekStart = GetMonday(today);
        var startDate = currentWeekStart.AddDays(-((WeekCount - 1) * 7));
        var endDate = startDate.AddDays((WeekCount * 7) - 1);
        var days = ReviewActivityAggregator.Aggregate(
            events,
            startDate,
            endDate,
            localTimeZone);
        var maximumReviews = days.Max(day => day.Reviews);
        var weeks = Enumerable.Range(0, WeekCount)
            .Select(weekIndex =>
            {
                var weekDays = days.Skip(weekIndex * 7).Take(7)
                    .Select(day => CreateDay(day, maximumReviews, culture, language))
                    .ToArray();
                return new StatisticsActivityWeek(weekDays);
            })
            .ToArray();
        return new StatisticsActivityHeatmapData(weeks);
    }

    private static StatisticsActivityDay CreateDay(
        DailyReviewActivity day,
        int maximumReviews,
        CultureInfo culture,
        string language)
    {
        var level = day.Reviews == 0 || maximumReviews == 0
            ? 0
            : Math.Clamp((int)Math.Ceiling(day.Reviews / (double)maximumReviews * 4), 1, 4);
        var date = day.Date.ToDateTime(TimeOnly.MinValue).ToString("d", culture);
        var count = day.Reviews.ToString("N0", culture);
        return new StatisticsActivityDay(
            day.Date,
            day.Reviews,
            ActivityBrushes[level],
            UiText.Format("StatisticsActivityDayTooltip", language, date, count));
    }

    private static DateOnly GetMonday(DateOnly date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}

internal sealed record StatisticsActivityWeek(IReadOnlyList<StatisticsActivityDay> Days);

internal sealed record StatisticsActivityDay(
    DateOnly Date,
    int Reviews,
    Brush Fill,
    string AccessibleDescription);
