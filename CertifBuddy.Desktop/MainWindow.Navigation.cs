using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private MainPage _currentPage = MainPage.Home;
    private SettingsSection _currentSettingsSection = SettingsSection.Reviews;
    private bool _isRefreshingSettingsNavigation;
    private readonly Action<Uri> _openExternalLink;
    private static readonly Uri OtherResourcesUri = new(
        "https://dev.azure.com/exakis-lyn-log-net/Exakis%20-%20Collectif%20Industrialisation%20et%20Amelioration/_wiki/wikis/Exakis%20-%20CIA%20Wiki/53/Certifications");

    private static void OpenExternalLink(Uri uri)
    {
        using var process = Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
        {
            UseShellExecute = true
        });
    }

    private void OpenOtherResources_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _openExternalLink(OtherResourcesUri);
        }
        catch (Exception exception) when (exception is Win32Exception
            or InvalidOperationException
            or System.IO.IOException
            or System.Security.SecurityException)
        {
            MessageBox.Show(this,
                CertifBuddy.Core.UiText.Format("OtherResourcesOpenFailedMessage", _uiLanguage, exception.Message),
                Text("OtherResourcesOpenFailedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void NavigateHome_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Home);

    private void NavigatePackages_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Packages);

    private void NavigateLibrary_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Library);

    private void NavigateStatistics_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Statistics);

    private void NavigateSettings_Click(object sender, RoutedEventArgs e) =>
        NavigateToSettings(SettingsSection.Reviews);

    private void NavigateReviewSettings_Click(object sender, RoutedEventArgs e) =>
        NavigateToSettings(SettingsSection.Reviews);

    private void NavigateCompanionSettings_Click(object sender, RoutedEventArgs e) =>
        NavigateToSettings(SettingsSection.Companion);

    private void SettingsSection_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingSettingsNavigation
            || sender is not System.Windows.Controls.RadioButton
            {
                IsChecked: true,
                Tag: string section
            })
        {
            return;
        }

        if (Enum.TryParse<SettingsSection>(section, out var selectedSection))
        {
            NavigateToSettings(selectedSection);
        }
    }

    private void NavigateToSettings(SettingsSection section)
    {
        if (_currentPage == MainPage.Settings
            && _currentSettingsSection == SettingsSection.Companion
            && section != SettingsSection.Companion)
        {
            CloseBubblePreview();
        }

        _currentSettingsSection = section;
        NavigateTo(MainPage.Settings);
    }

    private void NavigateTo(MainPage page)
    {
        _currentPage = page;
        if (page != MainPage.Settings || _currentSettingsSection != SettingsSection.Companion)
        {
            CloseBubblePreview();
        }

        UpdateNavigation(page);
        if (page == MainPage.Library)
        {
            EnsureLibraryLoaded();
        }

        if (page == MainPage.Statistics)
        {
            RefreshStatisticsSummary();
            RefreshStatisticsTimeline();
        }
    }

    private void UpdateNavigation(MainPage page)
    {
        var navigationItems = new[]
        {
            (
                Page: MainPage.Home,
                Button: NavigationHomeButton,
                LabelKey: "NavigationHome"),
            (
                Page: MainPage.Library,
                Button: NavigationLibraryButton,
                LabelKey: "NavigationLibrary"),
            (
                Page: MainPage.Packages,
                Button: NavigationPackagesButton,
                LabelKey: "NavigationPackages"),
            (
                Page: MainPage.Statistics,
                Button: NavigationStatisticsButton,
                LabelKey: "NavigationStatistics"),
            (
                Page: MainPage.Settings,
                Button: NavigationSettingsButton,
                LabelKey: "NavigationSettings")
        };

        foreach (var item in navigationItems)
        {
            var isActive = item.Page == page;
            var label = Text(item.LabelKey);
            var accessKeyMarkerIndex = label.IndexOf('_');
            if (accessKeyMarkerIndex < 0 || accessKeyMarkerIndex == label.Length - 1)
            {
                throw new InvalidOperationException(
                    $"Navigation label '{item.LabelKey}' must define an access key.");
            }

            item.Button.Style = (Style)FindResource(
                isActive ? "ActiveNavigationButtonStyle" : "NavigationButtonStyle");
            AutomationProperties.SetName(
                item.Button,
                label.Replace("_", string.Empty, StringComparison.Ordinal));
            AutomationProperties.SetAcceleratorKey(
                item.Button,
                $"Alt+{char.ToUpperInvariant(label[accessKeyMarkerIndex + 1])}");
            AutomationProperties.SetItemStatus(
                item.Button,
                isActive ? Text("NavigationCurrentPageStatus") : string.Empty);
        }

        HomePageContent.Visibility = page == MainPage.Home
            ? Visibility.Visible
            : Visibility.Collapsed;
        LibraryPageContent.Visibility = page == MainPage.Library
            ? Visibility.Visible
            : Visibility.Collapsed;
        PackagesPageContent.Visibility = page == MainPage.Packages
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsPageContent.Visibility = page == MainPage.Statistics
            ? Visibility.Visible
            : Visibility.Collapsed;
        ReviewSettingsPageContent.Visibility = page == MainPage.Settings
            && _currentSettingsSection == SettingsSection.Reviews
            ? Visibility.Visible
            : Visibility.Collapsed;
        CompanionSettingsPageContent.Visibility = page == MainPage.Settings
            && _currentSettingsSection == SettingsSection.Companion
            ? Visibility.Visible
            : Visibility.Collapsed;
        ApplicationSettingsPageContent.Visibility = page == MainPage.Settings
            && _currentSettingsSection == SettingsSection.Application
            ? Visibility.Visible
            : Visibility.Collapsed;
        SettingsSectionNavigation.Visibility = page == MainPage.Settings
            ? Visibility.Visible
            : Visibility.Collapsed;

        _isRefreshingSettingsNavigation = true;
        try
        {
            SettingsReviewsTab.IsChecked = _currentSettingsSection == SettingsSection.Reviews;
            SettingsCompanionTab.IsChecked = _currentSettingsSection == SettingsSection.Companion;
            SettingsApplicationTab.IsChecked = _currentSettingsSection == SettingsSection.Application;
        }
        finally
        {
            _isRefreshingSettingsNavigation = false;
        }
    }

    private enum MainPage
    {
        Home,
        Library,
        Packages,
        Statistics,
        Settings
    }

    private enum SettingsSection
    {
        Reviews,
        Companion,
        Application
    }
}
