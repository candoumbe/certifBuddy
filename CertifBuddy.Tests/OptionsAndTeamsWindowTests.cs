using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    [WpfApplicationTestMethod]
    public void OptionsAndTeamsBehavior_TracksMeetingAndDetectionFailures()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);
        var package = CreatePackageData(1);
        Store.CreatePackage(package.Package, package.Cards, package.Package.CreatedAt);
        Store.SaveSettings(Store.GetSettings() with { ActivePackageId = package.Package.Id });

        VerifyOptionsAndTeamsBehavior();
    }

    [WpfApplicationTestMethod]
    public void LockingTheSession_DoesNotResetCountdownAndDefersReviewUntilUnlock()
    {
        var application = Application.Current;
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/MagellanTokens.xaml")
        });
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/CertifBuddy.Desktop;component/Styles/SharedStyles.xaml")
        });
        MagellanTheme.SetPreference(ThemePreference.Light);

        MainWindow? window = null;
        try
        {
            var package = CreatePackageData(1);
            Store.CreatePackage(package.Package, package.Cards, package.Package.CreatedAt);
            Store.SaveSettings(Store.GetSettings() with
            {
                ActivePackageId = package.Package.Id,
                AssistantEnabled = true,
                PauseDuringTeamsMeetings = false,
                UseFixedSchedule = false
            });

            var clock = new TeamsTestClock();
            var session = new AssistantSession(initiallyActive: true, timeProvider: clock);
            var nextPresentationAt = session.NextPresentationAt;
            window = new MainWindow(session, Store, () => false);

            SetSystemLocked(window, true);
            Assert.IsTrue(session.IsActive);
            Assert.AreEqual(nextPresentationAt, session.NextPresentationAt);

            clock.Now += TimeSpan.FromMinutes(10);
            Assert.IsTrue(session.CanPresent);
            InvokeReviewTimerTick(window);
            Assert.IsFalse(session.IsSeriesActive);
            Assert.IsFalse(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());

            SetSystemLocked(window, false);
            InvokeReviewTimerTick(window);

            Assert.IsFalse(session.IsSeriesActive);
            Assert.IsTrue(Application.Current.Windows.OfType<ReviewInvitationWindow>().Any());
            Assert.IsFalse(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());
        }
        finally
        {
            window?.Close();
        }
    }

    // WPF allows only one Application per test process; reuse the existing STA UI test host.
    private void VerifyOptionsAndTeamsBehavior()
    {
        var synchronizationContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(
            new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        var originalSettings = Store.GetSettings();
        Store.SaveSettings(originalSettings with
        {
            AssistantEnabled = true,
            PauseDuringTeamsMeetings = true,
            UseFixedSchedule = false,
            UiLanguage = "fr"
        });
        var clock = new TeamsTestClock();
        var session = new AssistantSession(initiallyActive: true, timeProvider: clock);
        var meetingActive = false;
        var detectorCalls = 0;
        var updateChecks = 0;
        var updateCheck = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failDetection = false;
        var companions = Application.Current.Windows.OfType<CompanionWindow>().ToHashSet();
        var window = new MainWindow(
            session,
            Store,
            () =>
            {
                Interlocked.Increment(ref detectorCalls);
                if (failDetection)
                {
                    throw new InvalidOperationException("Teams accessibility unavailable");
                }

                return meetingActive;
            },
            checkForUpdates: () =>
            {
                updateChecks++;
                return updateCheck.Task;
            });
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var timerField = typeof(MainWindow).GetField("_teamsTimer", flags);
        var runningField = typeof(MainWindow).GetField("_isTeamsDetectionRunning", flags);
        try
        {
            Assert.IsNotNull(timerField);
            Assert.IsNotNull(runningField);
            Assert.IsInstanceOfType<DispatcherTimer>(timerField.GetValue(window)).Stop();
            var companion = Application.Current.Windows.OfType<CompanionWindow>()
                .Single(candidate => !companions.Contains(candidate));
            companion.SetCompanionVisible(true);
            DetectMeeting();

            var countdown = Control<MenuItem>(companion, "NextQuestionCountdown");
            var menu = Control<ContextMenu>(companion, "CompanionContextMenu");
            Assert.Contains(countdown, menu.Items.Cast<object>());
            Assert.IsFalse(countdown.IsEnabled);
            Assert.IsNull(companion.FindName("CountdownPanel"));
            Assert.AreEqual(128d, companion.Height);
            Assert.AreEqual(Visibility.Visible, countdown.Visibility);
            Assert.AreEqual("Prochaine question dans 00:10:00.", countdown.Header);
            menu.PlacementTarget = Control<Grid>(companion, "CompanionSurface");
            menu.IsOpen = true;
            clock.Now += TimeSpan.FromSeconds(1);
            DetectMeeting();
            Assert.IsTrue(menu.IsOpen);
            Assert.AreEqual("Prochaine question dans 00:09:59.", countdown.Header);
            Assert.AreEqual(countdown.Header, Control<TextBlock>(window, "NextSeriesStatus").Text);
            menu.IsOpen = false;

            Control<MenuItem>(companion, "CompanionSettingsMenuItem")
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.IsTrue(window.IsVisible);
            Assert.AreEqual(Visibility.Visible,
                Control<Border>(window, "SettingsSectionNavigation").Visibility);
            Assert.AreEqual(Visibility.Visible,
                Control<Border>(window, "CompanionSettingsPageContent").Visibility);
            Control<Button>(window, "NavigationHomeButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var options = Control<Border>(window, "ApplicationSettingsPageContent");
            var reviews = Control<Border>(window, "ReviewSettingsPageContent");
            var home = Control<Border>(window, "HomePageContent");
            var language = Control<ComboBox>(window, "UiLanguageComboBox");
            Assert.AreEqual(Visibility.Visible, home.Visibility);
            Assert.AreEqual(Visibility.Collapsed, options.Visibility);
            Assert.IsTrue(IsDescendantOf(language, options));
            Assert.IsFalse(IsDescendantOf(language, home));
            Control<Button>(window, "NavigationSettingsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(Visibility.Visible, options.Visibility);
            Assert.AreEqual(Visibility.Collapsed, reviews.Visibility);
            Assert.IsTrue(Control<RadioButton>(window, "SettingsApplicationTab").IsChecked);
            var version = Control<TextBlock>(window, "ApplicationVersionText");
            var updateButton = Control<Button>(window, "CheckForUpdatesButton");
            Assert.IsTrue(IsDescendantOf(version, options));
            Assert.IsTrue(IsDescendantOf(updateButton, options));
            Assert.AreEqual(UpdateClient.GetApplicationVersion(), version.Text);
            updateButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.AreEqual(1, updateChecks);
            Assert.IsFalse(updateButton.IsEnabled);
            Assert.AreEqual(Visibility.Visible, Control<TextBlock>(window, "UpdateCheckingText").Visibility);
            updateCheck.SetResult();
            PumpUntil(() => updateButton.IsEnabled);
            Assert.IsTrue(updateButton.IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, Control<TextBlock>(window, "UpdateCheckingText").Visibility);
            var applicationTab = Control<RadioButton>(window, "SettingsApplicationTab");
            applicationTab.ApplyTemplate();
            var tabSurface = Assert.IsInstanceOfType<Border>(
                applicationTab.Template.FindName("TabSurface", applicationTab));
            Assert.AreEqual(0d, tabSurface.CornerRadius.BottomLeft);
            Assert.AreEqual(0d, tabSurface.CornerRadius.BottomRight);
            Assert.AreSame(window.FindResource("MagellanBorderSubtleBrush"), tabSurface.BorderBrush);
            Assert.IsFalse(Control<Border>(window, "SettingsPageSurface").Focusable);
            var settingsSurface = Control<Border>(window, "SettingsPageSurface");
            Assert.AreEqual(new Thickness(0), settingsSurface.BorderThickness);
            Assert.AreEqual(0d, settingsSurface.Margin.Left);
            Assert.AreEqual(0d, settingsSurface.Margin.Right);
            foreach (var scrollViewer in VisualDescendants(window).OfType<ScrollViewer>())
            {
                Assert.IsFalse(scrollViewer.Focusable);
                Assert.IsFalse(scrollViewer.IsTabStop);
            }
            Assert.AreEqual(Visibility.Visible,
                Control<Border>(window, "SettingsPageSurface").Visibility);
            var settingsTabs = Assert.IsInstanceOfType<StackPanel>(
                Control<RadioButton>(window, "SettingsApplicationTab").Parent);
            CollectionAssert.AreEqual(
                new[]
                {
                    Control<RadioButton>(window, "SettingsApplicationTab"),
                    Control<RadioButton>(window, "SettingsReviewsTab"),
                    Control<RadioButton>(window, "SettingsCompanionTab")
                },
                settingsTabs.Children.Cast<RadioButton>().ToArray());
            Control<RadioButton>(window, "SettingsReviewsTab").IsChecked = true;
            Assert.AreEqual(Visibility.Visible, reviews.Visibility);
            Control<RadioButton>(window, "SettingsApplicationTab").IsChecked = true;
            Assert.AreEqual(Visibility.Visible, options.Visibility);
            Assert.AreEqual(Visibility.Collapsed, home.Visibility);
            language.SelectedValue = "en";
            Assert.AreEqual("en", Store.GetSettings().UiLanguage);
            Assert.AreEqual("Next question in 00:09:59.", countdown.Header);
            Assert.AreEqual("Interface language", language.GetValue(System.Windows.Automation.AutomationProperties.NameProperty));
            Assert.AreEqual(Visibility.Visible, options.Visibility);
            language.SelectedValue = "fr";
            Assert.AreEqual("fr", Store.GetSettings().UiLanguage);
            Assert.AreEqual("Prochaine question dans 00:09:59.", countdown.Header);

            var systemTheme = Control<RadioButton>(window, "UiThemeSystemOption");
            Assert.IsTrue(IsDescendantOf(systemTheme, options));
            Assert.IsTrue(systemTheme.IsChecked, "The theme follows Windows by default.");
            Control<RadioButton>(window, "UiThemeDarkOption").IsChecked = true;
            Assert.AreEqual(ThemePreference.Dark, Store.GetSettings().UiTheme);
            Assert.AreSame(MagellanColorScheme.Dark, MagellanTheme.Current);
            Assert.AreEqual(MagellanColorScheme.Dark.Canvas, ((SolidColorBrush)window.Background).Color);
            Control<RadioButton>(window, "UiThemeLightOption").IsChecked = true;
            Assert.AreEqual(ThemePreference.Light, Store.GetSettings().UiTheme);
            Assert.AreSame(MagellanColorScheme.Light, MagellanTheme.Current);
            Assert.AreEqual(MagellanColorScheme.Light.Canvas, ((SolidColorBrush)window.Background).Color);

            Control<RadioButton>(window, "SettingsReviewsTab").IsChecked = true;
            Assert.AreEqual(Visibility.Visible, reviews.Visibility);
            var pauseToggle = Control<ToggleButton>(window, "PauseDuringTeamsMeetingsToggle");
            Assert.IsTrue(pauseToggle.IsChecked);
            pauseToggle.IsChecked = false;
            Assert.IsFalse(Store.GetSettings().PauseDuringTeamsMeetings);
            meetingActive = true;
            var callsBefore = detectorCalls;
            DetectMeeting();
            Assert.AreEqual(callsBefore, detectorCalls, "Opting out must stop Teams inspection.");
            Assert.IsTrue(session.IsActive);
            Assert.IsTrue(companion.IsVisible);

            pauseToggle.IsChecked = true;
            PumpUntil(() => !session.IsActive && !companion.IsVisible);
            Assert.IsTrue(Store.GetSettings().PauseDuringTeamsMeetings);
            Assert.IsTrue(Store.GetSettings().AssistantEnabled, "Automatic pause must not overwrite user intent.");
            Assert.IsFalse(session.CanPresentManually);
            Assert.IsFalse(Control<Button>(window, "StartButton").IsEnabled);
            Assert.IsFalse(Control<Button>(window, "PresentReviewButton").IsEnabled);
            Assert.IsTrue(Control<Button>(window, "CompanionVisibilityButton").IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, countdown.Visibility);
            Assert.IsFalse(companion.IsWandering);
            Assert.AreEqual(UiText.Get("AssistantPausedForTeams", "fr"),
                Control<TextBlock>(window, "AssistantStatus").Text);

            clock.Now += TimeSpan.FromHours(1);
            DetectMeeting();
            Assert.IsFalse(session.IsActive);
            meetingActive = false;
            DetectMeeting();
            Assert.IsTrue(session.IsActive);
            Assert.AreEqual(clock.Now + TimeSpan.FromMinutes(10), session.NextPresentationAt);
            Assert.IsFalse(session.CanPresent, "Missed questions must not be replayed.");
            Assert.IsTrue(companion.IsVisible);

            Control<Button>(window, "CompanionVisibilityButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() => !companion.IsVisible);
            meetingActive = true;
            DetectMeeting();
            meetingActive = false;
            DetectMeeting();
            Assert.IsFalse(companion.IsVisible, "A manually hidden companion must stay hidden after the meeting.");
            Control<Button>(window, "CompanionVisibilityButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Control<Button>(window, "PresentReviewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());
            Assert.AreEqual(Visibility.Collapsed, countdown.Visibility);
            var hide = Control<MenuItem>(companion, "HideCompanionMenuItem");
            Assert.IsTrue(hide.IsEnabled);
            hide.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            PumpUntil(() => !companion.IsVisible);
            Assert.IsFalse(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());
            Assert.IsTrue(session.IsActive);
            Assert.IsFalse(companion.IsQuestionDisplayed);
            Assert.AreEqual(Visibility.Visible, countdown.Visibility);
            Control<Button>(window, "CompanionVisibilityButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<Button>(window, "PresentReviewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());
            meetingActive = true;
            DetectMeeting();
            PumpUntil(() => !companion.IsVisible);
            Assert.IsFalse(Application.Current.Windows.OfType<ReviewPromptWindow>().Any());
            Assert.IsFalse(session.IsSeriesActive);

            var callsBeforeFailure = detectorCalls;
            var pendingDetection = window.RefreshTeamsMeetingAsync();
            failDetection = true;
            DetectMeeting();
            Assert.IsTrue(pendingDetection.IsCompleted);
            Assert.IsGreaterThanOrEqualTo(callsBeforeFailure + 2, detectorCalls);
            Assert.IsFalse(session.IsActive, "Detection failure must retain the last known meeting state.");
            Assert.IsFalse(companion.IsVisible);
            Assert.AreEqual(Visibility.Visible, Control<TextBlock>(window, "TeamsDetectionStatus").Visibility);
            failDetection = false;
            DetectMeeting();
            Assert.AreEqual(Visibility.Collapsed, Control<TextBlock>(window, "TeamsDetectionStatus").Visibility);

            Control<Button>(window, "PauseButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsFalse(Store.GetSettings().AssistantEnabled);
            meetingActive = false;
            DetectMeeting();
            Assert.IsFalse(session.IsActive, "A manual pause during a meeting must survive meeting exit.");

            meetingActive = true;
            DetectMeeting();
            pauseToggle.IsChecked = false;
            Assert.IsFalse(session.IsActive, "Opting out must not activate an already paused assistant.");
            Assert.IsTrue(companion.IsVisible);
            Assert.IsTrue(Control<Button>(window, "StartButton").IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, countdown.Visibility);
            hide.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            PumpUntil(() => !companion.IsVisible);
            Assert.IsFalse(session.IsActive);
        }
        finally
        {
            window.Close();
            Store.SaveSettings(originalSettings);
            UiResources.SetLanguage(originalSettings.UiLanguage);
            MagellanTheme.SetPreference(ThemePreference.Light);
            SynchronizationContext.SetSynchronizationContext(synchronizationContext);
        }

        void DetectMeeting()
        {
            PumpUntil(() => !(bool)runningField!.GetValue(window)!);
            var task = window.RefreshTeamsMeetingAsync();
            PumpUntil(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }
    }

    private static bool IsDescendantOf(DependencyObject child, DependencyObject parent)
    {
        for (var current = child; current is not null; current = LogicalTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, parent))
            {
                return true;
            }
        }

        return false;
    }

    private static void PumpUntil(Func<bool> condition)
    {
        var timeout = Stopwatch.StartNew();
        while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        Assert.IsTrue(condition(), "The WPF operation did not complete within ten seconds.");
    }

    private sealed class TeamsTestClock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static void SetSystemLocked(MainWindow window, bool isLocked)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var lockField = typeof(MainWindow).GetField("_isSystemLocked", flags);
        Assert.IsNotNull(lockField);
        lockField.SetValue(window, isLocked);

        var updateMethod = typeof(MainWindow).GetMethod("UpdateSystemAvailability", flags);
        Assert.IsNotNull(updateMethod);
        updateMethod.Invoke(window, null);
    }

    private static void InvokeReviewTimerTick(MainWindow window)
    {
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var tickMethod = typeof(MainWindow).GetMethod("ReviewTimer_Tick", flags);
        Assert.IsNotNull(tickMethod);
        tickMethod.Invoke(window, [null, EventArgs.Empty]);
    }
}
