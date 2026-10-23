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
        try
        {
            var now = DateTimeOffset.UtcNow;
            var packageId = SelectedPackage?.Package.Id;
            PackageStatisticsText.Text = packageId is null
                ? Text("NoPackageSelectedForStatistics")
                : FormatStatistics(_localStore.GetReviewStatistics(
                    packageId,
                    now));
            GlobalStatisticsText.Text = FormatStatistics(
                _localStore.GetReviewStatistics(null, now));
        }
        catch (LocalStorageException exception)
        {
            PackageStatisticsText.Text = Text("StatisticsNotLoaded");
            GlobalStatisticsText.Text = Text("StatisticsNotLoaded");
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }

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

        StatisticsCurrentScopeText.Text = selectedScope.PackageId is null
            ? Text("StatisticsGlobalScope")
            : UiText.Format("StatisticsPackageScope", _uiLanguage, selectedScope.DisplayName);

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
        try
        {
            filter.Validate();
            var timeline = _localStore.GetReviewTimelineStatistics(
                filter.PackageId,
                filter.StartDate,
                filter.EndDate,
                TimeZoneInfo.Local);
            RefreshStatisticsOutcomeDistribution(
                ReviewOutcomeDistributionAggregator.Aggregate(timeline.Periods));
            var hasEvents = timeline.Periods.Any(period => period.Presented > 0);
            if (hasEvents)
            {
                var chart = StatisticsTimelineChartData.Create(timeline, _uiLanguage);
                StatisticsTimelineGranularityText.Text = chart.GranularityLabel;
                StatisticsTimelineAxisMidpointText.Text = chart.AxisMidpoint.ToString(
                    "N0",
                    CultureInfo.CurrentCulture);
                StatisticsTimelineAxisMaximumText.Text = chart.AxisMaximum.ToString(
                    "N0",
                    CultureInfo.CurrentCulture);
                StatisticsTimelinePeriodsView.ItemsSource = chart.Periods;
            }
            else
            {
                StatisticsTimelinePeriodsView.ItemsSource = null;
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
        var total = (double)distribution.Total;
        return
        [
            CreateStatisticsOutcomeRow(
                "ReviewAgainCount",
                distribution.Again,
                total,
                Brushes.Firebrick),
            CreateStatisticsOutcomeRow(
                "ReviewHardCount",
                distribution.Hard,
                total,
                Brushes.SaddleBrown),
            CreateStatisticsOutcomeRow(
                "ReviewGoodCount",
                distribution.Good,
                total,
                Brushes.RoyalBlue),
            CreateStatisticsOutcomeRow(
                "ReviewEasyCount",
                distribution.Easy,
                total,
                Brushes.DarkGreen)
        ];
    }

    private StatisticsOutcomeRow CreateStatisticsOutcomeRow(
        string labelKey,
        int count,
        double total,
        Brush barBrush)
    {
        var label = Text(labelKey);
        return new StatisticsOutcomeRow(
            label,
            count,
            count / total,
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
            return;
        }

        var scopeName = selectedScope.PackageId is null
            ? Text("StatisticsGlobalScope")
            : UiText.Format("StatisticsPackageScope", _uiLanguage, selectedScope.DisplayName);
        StatisticsSummaryScopeText.Text = UiText.Format(
            "StatisticsCurrentSummaryScope",
            _uiLanguage,
            scopeName);

        try
        {
            var statistics = _localStore.GetReviewStatistics(
                selectedScope.PackageId,
                DateTimeOffset.UtcNow);
            StatisticsSummaryText.Text = FormatStatistics(statistics);
            StatisticsSummaryEmptyState.Visibility = statistics.Presented == 0
                ? Visibility.Visible
                : Visibility.Collapsed;
            StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            ShowPackageStorageError("StatisticsNotLoaded", exception);
        }
    }

    private void ClearStatisticsSummary()
    {
        StatisticsSummaryScopeText.Text = string.Empty;
        StatisticsSummaryText.Text = string.Empty;
        StatisticsSummaryEmptyState.Visibility = Visibility.Collapsed;
        StatisticsSummaryErrorState.Visibility = Visibility.Collapsed;
    }

    private void ShowStatisticsDateRangeError()
    {
        StatisticsFilterErrorText.Visibility = Visibility.Visible;
        ClearStatisticsTimeline();
    }

    private void ClearStatisticsTimeline()
    {
        StatisticsTimelinePeriodsView.ItemsSource = null;
        StatisticsTimelineChart.Visibility = Visibility.Collapsed;
        StatisticsTimelineEmptyState.Visibility = Visibility.Collapsed;
        StatisticsTimelineErrorState.Visibility = Visibility.Collapsed;
        StatisticsOutcomeDistributionView.ItemsSource = null;
        StatisticsOutcomeDistributionView.Visibility = Visibility.Collapsed;
        StatisticsOutcomeEmptyState.Visibility = Visibility.Collapsed;
    }

    private string FormatStatistics(ReviewStatistics statistics)
    {
        var nextDueAt = statistics.NextDueAt?.ToLocalTime().ToString(
            "g",
            CultureInfo.CurrentCulture)
            ?? Text("NoUpcomingDeadline");
        var averageReviewLevel = statistics.AverageReviewLevel?.ToString(
            "0.0",
            CultureInfo.CurrentCulture)
            ?? "—";

        return string.Join(
            Environment.NewLine,
            $"{Text("PromptsShown")}: {statistics.Presented}",
            $"{Text("ReviewAgainCount")}: {statistics.Again}",
            $"{Text("ReviewHardCount")}: {statistics.Hard}",
            $"{Text("ReviewGoodCount")}: {statistics.Good}",
            $"{Text("ReviewEasyCount")}: {statistics.Easy}",
            $"{Text("ReviewPassedCount")}: {statistics.Passed}",
            $"{Text("ReviewNoResultCount")}: {statistics.NoResult}",
            $"{Text("CardsDue")}: {statistics.CardsDue}",
            $"{Text("NextDueDate")}: {nextDueAt}",
            $"{Text("AverageReviewLevel")}: {averageReviewLevel}/5");
    }

    private StatisticsPackageOption? SelectedStatisticsPackage =>
        StatisticsPackageComboBox.SelectedItem as StatisticsPackageOption;

    private sealed record StatisticsPackageOption(string? PackageId, string DisplayName);

    private sealed record StatisticsOutcomeRow(
        string Label,
        int Count,
        double Ratio,
        Brush BarBrush,
        string AccessibleText);
}
