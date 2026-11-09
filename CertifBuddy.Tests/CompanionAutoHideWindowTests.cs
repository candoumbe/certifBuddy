using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    [STATestMethod]
    public void Assistant_AutoHidesCompanionAfterFinalSeriesQuestion_WhenEnabled()
    {
        var application = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var previousLanguage = UiResources.CurrentLanguage;
        var originalSettings = Store.GetSettings();
        UiResources.SetLanguage("fr");
        MainWindow? window = null;
        try
        {
            var packageData = CreatePackageData(1);
            Store.CreatePackage(packageData.Package, packageData.Cards, packageData.Package.CreatedAt);
            Store.SaveSettings(originalSettings with
            {
                ActivePackageId = packageData.Package.Id,
                ReviewPackageIds = null,
                AssistantEnabled = false,
                QuestionsPerSeries = 1,
                UseFixedSchedule = false,
                PauseDuringTeamsMeetings = false,
                AutoHideCompanionAfterSeries = false
            });

            var companions = Application.Current.Windows.OfType<CompanionWindow>().ToHashSet();
            var session = new AssistantSession(questionsPerSeries: 1);
            window = new MainWindow(session, Store, () => false);
            window.Show();
            var companion = Application.Current.Windows.OfType<CompanionWindow>()
                .Single(candidate => !companions.Contains(candidate));
            PumpUntil(() => companion.IsVisible);

            Control<Button>(window, "NavigationSettingsButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<RadioButton>(window, "SettingsCompanionTab").IsChecked = true;
            var autoHideOption = Control<ToggleButton>(window, "AutoHideCompanionAfterSeriesToggle");
            Assert.IsFalse(autoHideOption.IsChecked,
                "The option must be disabled until the user enables it.");
            autoHideOption.IsChecked = true;
            Assert.IsTrue(Store.GetSettings().AutoHideCompanionAfterSeries);
            Control<Button>(window, "NavigationHomeButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var startButton = Control<Button>(window, "StartButton");
            Assert.IsTrue(startButton.IsEnabled);
            startButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var prompt = Application.Current.Windows.OfType<ReviewPromptWindow>().Single();
            Assert.IsTrue(session.IsSeriesActive);
            PumpUntil(() => prompt.HasReviewEvent);
            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<Button>(prompt, "GoodButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            PumpUntil(() => !prompt.IsVisible && !companion.IsVisible);
            Assert.AreEqual(ReviewOutcome.Good, prompt.RecordedOutcome);
            Assert.IsFalse(session.IsSeriesActive);
        }
        finally
        {
            window?.Close();
            Store.SaveSettings(originalSettings);
            UiResources.SetLanguage(previousLanguage);
            application.Shutdown();
        }
    }

}
