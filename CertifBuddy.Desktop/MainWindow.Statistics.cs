using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _isRefreshingStatisticsFilters;

    private void InitializeStatisticsFilters()
    {
        var filter = ReviewTimelineFilter.ForLastThirtyDays(
            DateOnly.FromDateTime(DateTime.Now));
        _isRefreshingStatisticsFilters = true;
        try
        {
            StatisticsStartDatePicker.SelectedDate = filter.StartDate.ToDateTime(TimeOnly.MinValue);
            StatisticsEndDatePicker.SelectedDate = filter.EndDate.ToDateTime(TimeOnly.MinValue);
        }
        finally
        {
            _isRefreshingStatisticsFilters = false;
        }
    }

    private void StatisticsPackageComboBox_SelectionChanged(
        object sender,
        RoutedEventArgs e)
    {
        if (!_isRefreshingStatisticsFilters)
        {
            RefreshStatisticsSummary();
            RefreshStatisticsTimeline();
        }
    }

    private void StatisticsDatePicker_SelectedDateChanged(
        object? sender,
        RoutedEventArgs e)
    {
        if (!_isRefreshingStatisticsFilters)
        {
            RefreshStatisticsTimeline();
        }
    }

    private void ApplyStatisticsFilters_Click(object sender, RoutedEventArgs e) =>
        RefreshStatisticsTimeline();

    private void RefreshStatistics()
    {
        RefreshStatisticsSummary();
        RefreshStatisticsTimeline();
    }

    private void RefreshStatisticsPackageOptions(
        IReadOnlyList<PackageSummary> summaries)
    {
        var selectedPackageId = SelectedStatisticsPackage?.PackageId;
        var options = new List<StatisticsPackageOption>
        {
            new(null, Text("StatisticsGlobalScope"))
        };
        options.AddRange(summaries.Select(summary =>
            new StatisticsPackageOption(summary.Package.Id, summary.Package.Name)));

        _isRefreshingStatisticsFilters = true;
        try
        {
            StatisticsPackageComboBox.ItemsSource = options;
            StatisticsPackageComboBox.SelectedItem = options.FirstOrDefault(
                option => option.PackageId == selectedPackageId) ?? options[0];
        }
        finally
        {
            _isRefreshingStatisticsFilters = false;
        }
    }

    private void RefreshStatisticsTimeline()
    {
        if (StatisticsPackageComboBox.SelectedItem is not StatisticsPackageOption selectedScope)
        {
            return;
        }

        if (StatisticsStartDatePicker.SelectedDate is not DateTime startDateTime
            || StatisticsEndDatePicker.SelectedDate is not DateTime endDateTime)
        {
            ShowStatisticsDateRangeError();
            return;
        }

        var filter = new ReviewTimelineFilter(
            selectedScope.PackageId,
            DateOnly.FromDateTime(startDateTime),
            DateOnly.FromDateTime(endDateTime));
        if (filter.StartDate > filter.EndDate)
        {
            ShowStatisticsDateRangeError();
            return;
        }

        StatisticsFilterErrorText.Visibility = Visibility.Collapsed;
        StatisticsTimelineLineChart.UiLanguage = _uiLanguage;
        try
        {
            filter.Validate();
            var timeline = _localStore.GetReviewTimelineStatistics(
                filter.PackageId,
                filter.StartDate,
                filter.EndDate,
                TimeZoneInfo.Local);
            RefreshStatisticsLevelTimeline(filter, timeline);
            RefreshStatisticsOutcomeDistribution(
                ReviewOutcomeDistributionAggregator.Aggregate(timeline.Periods));
            var hasEvents = timeline.Periods.Any(period => period.Presented > 0);
            if (hasEvents)
            {
                var chart = StatisticsTimelineChartData.Create(timeline, _uiLanguage);
                StatisticsTimelineGranularityText.Text = chart.GranularityLabel;
                StatisticsTimelineLineChart.Periods = chart.Periods;
            }
            else
            {
                StatisticsTimelineLineChart.Periods = null;
            }

            StatisticsTimelineChart.Visibility = hasEvents
                ? Visibility.Visible
                : Visibility.Collapsed;
            StatisticsTimelineEmptyState.Visibility = hasEvents
                ? Visibility.Collapsed
                : Visibility.Visible;
            StatisticsTimelineErrorState.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ClearStatisticsTimeline();
            StatisticsTimelineErrorState.Visibility = Visibility.Visible;
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }
    }

    private void RefreshStatisticsLevelTimeline(
        ReviewTimelineFilter filter, ReviewTimelineStatistics timeline)
    {
        StatisticsLevelTimelineLineChart.UiLanguage = _uiLanguage;
        var levels = _localStore.GetCardLevelTimeline(
            filter.PackageId, filter.StartDate, filter.EndDate, TimeZoneInfo.Local, DateTimeOffset.UtcNow);
        var hasCards = levels.Any(period => period.Distribution.Total > 0);
        var totalsTimeline = timeline with
        {
            Periods = timeline.Periods.Select((period, index) =>
                period with { Presented = levels[index].Distribution.Total }).ToArray()
        };
        var chart = StatisticsTimelineChartData.Create(totalsTimeline, _uiLanguage);
        StatisticsLevelTimelineLineChart.LevelPeriods = hasCards ? levels : null;
        StatisticsLevelTimelineLineChart.Periods = hasCards ? chart.Periods : null;
        StatisticsLevelTimelineChart.Visibility = hasCards ? Visibility.Visible : Visibility.Collapsed;
        StatisticsLevelTimelineEmptyState.Visibility = hasCards ? Visibility.Collapsed : Visibility.Visible;
        var brushes = StatisticsPieChartData.CategoryBrushes(MagellanTheme.Current);
        StatisticsLevelTimelineLegend.ItemsSource = Enumerable.Range(0, 7).Select(index => new
        {
            Label = index == 0
                ? Text("StatisticsUnseenCards")
                : UiText.Format("StatisticsCardLevel", _uiLanguage,
                    index == 6 ? "5+" : (index - 1).ToString(CultureInfo.InvariantCulture)),
            Fill = brushes[index]
        }).ToArray();
    }

    private void RefreshStatisticsOutcomeDistribution(
        ReviewOutcomeDistribution distribution)
    {
        var hasAssessments = distribution.Total > 0;
        StatisticsOutcomeDistributionView.ItemsSource = hasAssessments
            ? CreateStatisticsOutcomeRows(distribution)
            : null;
        StatisticsOutcomeDistributionView.Visibility = hasAssessments
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsOutcomeEmptyState.Visibility = hasAssessments
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private IReadOnlyList<StatisticsOutcomeRow> CreateStatisticsOutcomeRows(
        ReviewOutcomeDistribution distribution)
    {
        // Bars are scaled relative to the most frequent outcome so the largest one fills the gauge.
        var maximum = (double)Math.Max(
            Math.Max(distribution.Again, distribution.Hard),
            Math.Max(distribution.Good, distribution.Easy));
        return
        [
            CreateStatisticsOutcomeRow(
                "ReviewAgainCount",
                distribution.Again,
                maximum,
                MagellanTheme.Current.ErrorBrush),
            CreateStatisticsOutcomeRow(
                "ReviewHardCount",
                distribution.Hard,
                maximum,
                MagellanTheme.Current.WarningBrush),
            CreateStatisticsOutcomeRow(
                "ReviewGoodCount",
                distribution.Good,
                maximum,
                MagellanTheme.Current.SuccessBrush),
            CreateStatisticsOutcomeRow(
                "ReviewEasyCount",
                distribution.Easy,
                maximum,
                MagellanTheme.Current.InfoBrush)
        ];
    }

    private StatisticsOutcomeRow CreateStatisticsOutcomeRow(
        string labelKey,
        int count,
        double maximum,
        Brush barBrush)
    {
        var label = Text(labelKey);
        return new StatisticsOutcomeRow(
            label,
            count,
            maximum > 0 ? count / maximum : 0,
            barBrush,
            UiText.Format(
                "StatisticsOutcomeAccessibleValue",
                _uiLanguage,
                label,
                count));
    }

    private void RefreshStatisticsSummary()
    {
        if (SelectedStatisticsPackage is not { } selectedScope)
        {
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            StatisticsActivityWeeksView.ItemsSource = null;
            StatisticsActivityErrorState.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var now = DateTimeOffset.UtcNow;
            var statistics = _localStore.GetReviewStatistics(
                selectedScope.PackageId,
                now);
            var cardDistribution = _localStore.GetPackageCardReviewDistribution(
                selectedScope.PackageId,
                now);
            StatisticsSummaryRows.ItemsSource = CreateStatisticsSummaryRows(statistics);
            RefreshStatisticsCardDistribution(cardDistribution);
            StatisticsSummaryEmptyState.Visibility = statistics.Presented == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;

            var activity = StatisticsActivityHeatmapData.Create(
                _localStore.GetReviewEvents(selectedScope.PackageId),
                DateOnly.FromDateTime(DateTime.Now),
                TimeZoneInfo.Local,
                _uiLanguage);
            StatisticsActivityWeeksView.ItemsSource = activity.Weeks;
            StatisticsActivityErrorState.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            StatisticsActivityWeeksView.ItemsSource = null;
            StatisticsActivityErrorState.Visibility = Visibility.Visible;
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }
    }

    private void RefreshStatisticsCardDistribution(
        PackageCardReviewDistribution distribution)
    {
        var chart = StatisticsPieChartData.Create(distribution, _uiLanguage);
        StatisticsCardDistributionView.ItemsSource = chart.Slices;
        StatisticsCardDistributionChart.Visibility = chart.Total > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsCardDistributionEmptyState.Visibility = chart.Total > 0
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private IReadOnlyList<StatisticsSummaryRow> CreateStatisticsSummaryRows(
        ReviewStatistics statistics)
    {
        var nextDueAt = statistics.NextDueAt?.ToLocalTime().ToString(
            "g",
            CultureInfo.CurrentCulture)
            ?? Text("NoUpcomingDeadline");
        var averageReviewLevel = statistics.AverageReviewLevel?.ToString(
            "0.0",
            CultureInfo.CurrentCulture)
            ?? "—";

        return
        [
            CreateStatisticsSummaryRow("PromptsShown", statistics.Presented),
            CreateStatisticsSummaryRow("ReviewAgainCount", statistics.Again, MagellanTheme.Current.ErrorBrush),
            CreateStatisticsSummaryRow("ReviewHardCount", statistics.Hard, MagellanTheme.Current.WarningBrush),
            CreateStatisticsSummaryRow("ReviewGoodCount", statistics.Good, MagellanTheme.Current.SuccessBrush),
            CreateStatisticsSummaryRow("ReviewEasyCount", statistics.Easy, MagellanTheme.Current.InfoBrush),
            CreateStatisticsSummaryRow("ReviewPassedCount", statistics.Passed),
            CreateStatisticsSummaryRow("ReviewNoResultCount", statistics.NoResult),
            CreateStatisticsSummaryRow("CardsDue", statistics.CardsDue),
            new StatisticsSummaryRow(Text("NextDueDate"), nextDueAt, MagellanTheme.Current.SecondaryTextBrush),
            new StatisticsSummaryRow(
                Text("AverageReviewLevel"),
                averageReviewLevel,
                MagellanTheme.Current.SecondaryTextBrush)
        ];
    }

    private StatisticsSummaryRow CreateStatisticsSummaryRow(
        string labelKey,
        int value,
        Brush? valueBrush = null) =>
        new(
            Text(labelKey),
            value.ToString("N0", CultureInfo.CurrentCulture),
            valueBrush ?? MagellanTheme.Current.SecondaryTextBrush);

    private void ClearStatisticsSummary()
    {
        StatisticsSummaryRows.ItemsSource = null;
        StatisticsSummaryEmptyState.Visibility = Visibility.Collapsed;
        StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;
        StatisticsCardDistributionView.ItemsSource = null;
        StatisticsCardDistributionChart.Visibility = Visibility.Collapsed;
        StatisticsCardDistributionEmptyState.Visibility = Visibility.Collapsed;
    }

    private void ShowStatisticsDateRangeError()
    {
        StatisticsFilterErrorText.Visibility = Visibility.Visible;
        ClearStatisticsTimeline();
    }

    private void ClearStatisticsTimeline()
    {
        StatisticsLevelTimelineLineChart.LevelPeriods = null;
        StatisticsLevelTimelineLineChart.Periods = null;
        StatisticsLevelTimelineChart.Visibility = Visibility.Collapsed;
        StatisticsLevelTimelineEmptyState.Visibility = Visibility.Collapsed;
        StatisticsLevelTimelineLegend.ItemsSource = null;
        StatisticsTimelineLineChart.Periods = null;
        StatisticsTimelineChart.Visibility = Visibility.Collapsed;
        StatisticsTimelineEmptyState.Visibility = Visibility.Collapsed;
        StatisticsTimelineErrorState.Visibility = Visibility.Collapsed;
        StatisticsOutcomeDistributionView.ItemsSource = null;
        StatisticsOutcomeDistributionView.Visibility = Visibility.Collapsed;
        StatisticsOutcomeEmptyState.Visibility = Visibility.Collapsed;
    }

    private StatisticsPackageOption? SelectedStatisticsPackage =>
        StatisticsPackageComboBox.SelectedItem as StatisticsPackageOption;

    private sealed record StatisticsPackageOption(string? PackageId, string DisplayName);

    private sealed record StatisticsSummaryRow(string Label, string Value, Brush ValueBrush);

    private sealed record StatisticsOutcomeRow(
        string Label,
        int Count,
        double Ratio,
        Brush BarBrush,
        string AccessibleText);
}
