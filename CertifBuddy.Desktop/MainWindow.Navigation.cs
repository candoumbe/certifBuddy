using System.Windows;
using System.Windows.Automation;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private MainPage _currentPage = MainPage.Home;

    private void NavigateHome_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Home);

    private void NavigatePackages_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Packages);

    private void NavigateStatistics_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Statistics);

    private void NavigateAvatar_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Avatar);

    private void NavigateOptions_Click(object sender, RoutedEventArgs e) =>
        NavigateTo(MainPage.Options);

    private void NavigateTo(MainPage page)
    {
        _currentPage = page;
        UpdateNavigation(page);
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
                Page: MainPage.Packages,
                Button: NavigationPackagesButton,
                LabelKey: "NavigationPackages"),
            (
                Page: MainPage.Statistics,
                Button: NavigationStatisticsButton,
                LabelKey: "NavigationStatistics"),
            (
                Page: MainPage.Avatar,
                Button: NavigationAvatarButton,
                LabelKey: "NavigationAvatar"),
            (
                Page: MainPage.Options,
                Button: NavigationOptionsButton,
                LabelKey: "NavigationOptions")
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
        PackagesPageContent.Visibility = page == MainPage.Packages
            ? Visibility.Visible
            : Visibility.Collapsed;
        StatisticsPageContent.Visibility = page == MainPage.Statistics
            ? Visibility.Visible
            : Visibility.Collapsed;
        AvatarPageContent.Visibility = page == MainPage.Avatar
            ? Visibility.Visible
            : Visibility.Collapsed;
        OptionsPageContent.Visibility = page == MainPage.Options
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private enum MainPage
    {
        Home,
        Packages,
        Statistics,
        Avatar,
        Options
    }
}
