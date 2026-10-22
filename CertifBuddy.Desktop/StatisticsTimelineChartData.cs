using System.Globalization;
using System.IO;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

internal sealed record StatisticsTimelineChartData(
    string GranularityLabel,
    long AxisMaximum,
    long AxisMidpoint,
    IReadOnlyList<StatisticsTimelineChartPeriod> Periods)
{
    public static StatisticsTimelineChartData Create(
        ReviewTimelineStatistics timeline,
        string language)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var culture = language switch
        {
            "fr" => CultureInfo.GetCultureInfo("fr-FR"),
            "en" => CultureInfo.GetCultureInfo("en-US"),
            _ => throw new ArgumentOutOfRangeException(nameof(language))
        };
        var maximumPresented = timeline.Periods
            .Select(period => period.Presented)
            .DefaultIfEmpty()
            .Max();
        if (maximumPresented < 0 || timeline.Periods.Any(period => period.Presented < 0))
        {
            throw new InvalidDataException("Un agrégat de présentations ne peut pas être négatif.");
        }

        var axisMaximum = Math.Max(2L, ((long)maximumPresented + 1) / 2 * 2);
        var granularityKey = timeline.Granularity switch
        {
            ReviewTimelineGranularity.Daily => "StatisticsGranularityDaily",
            ReviewTimelineGranularity.Weekly => "StatisticsGranularityWeekly",
            ReviewTimelineGranularity.Monthly => "StatisticsGranularityMonthly",
            _ => throw new ArgumentOutOfRangeException(nameof(timeline.Granularity))
        };
        var periods = timeline.Periods
            .Select(period =>
            {
                var periodLabel = FormatPeriod(period, timeline.Granularity, culture);
                var presentedDisplay = period.Presented.ToString("N0", culture);
                return new StatisticsTimelineChartPeriod(
                    periodLabel,
                    period.Presented,
                    axisMaximum,
                    $"{periodLabel}, {presentedDisplay} "
                        + UiText.Get("StatisticsPresentationsLabel", language));
            })
            .ToArray();

        return new StatisticsTimelineChartData(
            UiText.Get(granularityKey, language),
            axisMaximum,
            axisMaximum / 2,
            periods);
    }

    private static string FormatPeriod(
        ReviewTimelinePeriod period,
        ReviewTimelineGranularity granularity,
        CultureInfo culture)
    {
        return granularity == ReviewTimelineGranularity.Daily
            ? period.StartDate.ToString("d", culture)
            : $"{period.StartDate.ToString("d MMM", culture)} – "
                + period.EndDate.ToString("d MMM", culture);
    }
}

internal sealed record StatisticsTimelineChartPeriod(
    string PeriodLabel,
    int Presented,
    double AxisMaximum,
    string AccessibleDescription)
{
    public string PresentedDisplay =>
        Presented.ToString("N0", CultureInfo.CurrentCulture);
}
