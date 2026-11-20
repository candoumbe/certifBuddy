using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

public sealed partial class PackageQuestionsWindowTests
{
    [WpfApplicationTestMethod]
    public void CompanionReviewFlow_ShowsScheduledInvitationAndHonorsReviewPreferences()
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
        var previousLanguage = UiResources.CurrentLanguage;
        var originalSettings = Store.GetSettings();
        UiResources.SetLanguage("fr");
        MainWindow? window = null;
        try
        {
            var packageData = CreatePackageData(3);
            Store.CreatePackage(packageData.Package, packageData.Cards, packageData.Package.CreatedAt);
            Store.SaveSettings(originalSettings with
            {
                ActivePackageId = packageData.Package.Id,
                ReviewPackageIds = null,
                AssistantEnabled = true,
                QuestionsPerSeries = 2,
                IntervalSeconds = 60,
                UseFixedSchedule = false,
                PauseDuringTeamsMeetings = false,
                AutoHideCompanionAfterSeries = false,
                ClickReviewMode = ManualReviewMode.Infinite,
                BubbleSizePercent = 100
            });

            var clock = new CompanionTestClock(DateTimeOffset.UtcNow);
            var session = new AssistantSession(
                initiallyActive: true,
                interval: TimeSpan.FromMinutes(1),
                timeProvider: clock,
                questionsPerSeries: 2);
            clock.Advance(TimeSpan.FromMinutes(1));
            var previousCompanions = Application.Current.Windows.OfType<CompanionWindow>().ToHashSet();
            window = new MainWindow(session, Store, () => false);
            window.Show();
            var companion = Application.Current.Windows.OfType<CompanionWindow>()
                .Single(candidate => !previousCompanions.Contains(candidate));
            PumpUntil(() => companion.IsVisible);

            ReviewInvitationWindow? invitation = null;
            PumpUntil(() =>
            {
                invitation = Application.Current.Windows.OfType<ReviewInvitationWindow>()
                    .SingleOrDefault(candidate => candidate.IsVisible);
                return invitation is not null;
            });
            Assert.AreEqual(UiText.Get("ReviewInvitation", "fr"),
                Control<TextBlock>(invitation!, "InvitationText").Text);
            Assert.IsTrue(companion.IsVisible);
            invitation!.UpdateLayout();
            var startSeriesButton = Control<Button>(invitation, "ShowButton");
            var snoozeButton = Control<Button>(invitation, "SnoozeButton");
            Assert.AreEqual(452, invitation.Width);
            Assert.AreEqual(SizeToContent.Height, invitation.SizeToContent);
            Assert.AreEqual(
                Control<StackPanel>(invitation, "InvitationContent").ActualHeight + 26,
                invitation.ActualHeight,
                1.5);
            Assert.AreSame(
                invitation.FindResource("ReviewRevealButtonStyle"),
                startSeriesButton.Style);
            Assert.AreEqual(120, snoozeButton.MinWidth);
            Assert.AreEqual(startSeriesButton.ActualWidth, snoozeButton.ActualWidth * 2, 1);
            Assert.AreEqual(
                Control<Grid>(invitation, "ReviewInvitationActions").ActualWidth,
                Control<TextBlock>(invitation, "InvitationText").ActualWidth,
                0.5);
            Assert.AreEqual(
                startSeriesButton.TranslatePoint(new Point(), invitation).Y,
                snoozeButton.TranslatePoint(new Point(), invitation).Y,
                0.5);
            Assert.IsGreaterThan(
                startSeriesButton.TranslatePoint(new Point(), invitation).X,
                snoozeButton.TranslatePoint(new Point(), invitation).X);

            var originalInvitation = invitation!;
            ClickCompanion();
            Assert.IsFalse(originalInvitation.IsVisible);
            ClickCompanion();
            Assert.IsTrue(originalInvitation.IsVisible);

            Control<Button>(invitation!, "SnoozeButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() =>
            {
                var countdown = Control<MenuItem>(companion, "NextQuestionCountdown");
                return countdown.Visibility == Visibility.Visible
                    && countdown.Header?.ToString() is { } text
                    && text.StartsWith("Invitation reportée : encore ", StringComparison.Ordinal);
            });
            var contextMenu = Control<ContextMenu>(companion, "CompanionContextMenu");
            contextMenu.IsOpen = true;
            StringAssert.StartsWith(
                Control<MenuItem>(companion, "NextQuestionCountdown").Header?.ToString(),
                "Invitation reportée : encore ");
            contextMenu.IsOpen = false;
            ClickCompanion();
            PumpUntil(() =>
            {
                invitation = Application.Current.Windows.OfType<ReviewInvitationWindow>()
                    .SingleOrDefault(candidate => candidate.IsVisible);
                return invitation is not null;
            });
            Assert.IsFalse(Application.Current.Windows.OfType<ReviewPromptWindow>()
                .Any(candidate => !candidate.IsPreview && candidate.IsVisible));

            Control<Button>(invitation!, "ShowButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(session.IsSeriesActive);
            Assert.IsFalse(session.IsManualInfiniteReview);
            var firstPrompt = GetVisiblePrompt();
            Assert.AreEqual(500d, firstPrompt.Width, 1d);
            CompleteReview(firstPrompt);
            PumpUntil(() => !firstPrompt.IsVisible);

            ReviewPromptWindow? secondPrompt = null;
            PumpUntil(() =>
            {
                secondPrompt = Application.Current.Windows.OfType<ReviewPromptWindow>()
                    .SingleOrDefault(candidate =>
                        !candidate.IsPreview && candidate.IsVisible && !ReferenceEquals(candidate, firstPrompt));
                return secondPrompt is not null && secondPrompt.HasReviewEvent;
            });
            Assert.IsTrue(companion.IsVisible, "The companion stays visible between questions.");
            CompleteReview(secondPrompt!);
            PumpUntil(() => !session.IsSeriesActive && companion.IsVisible);

            Control<Button>(window, "NavigationSettingsButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<RadioButton>(window, "SettingsReviewsTab").IsChecked = true;
            var oneQuestionOption = Control<RadioButton>(window, "ManualQuestionRadioButton");
            var oneSeriesOption = Control<RadioButton>(window, "ManualSeriesRadioButton");
            var infiniteOption = Control<RadioButton>(window, "ManualInfiniteRadioButton");
            Assert.IsFalse(oneQuestionOption.IsChecked);
            Assert.IsFalse(oneSeriesOption.IsChecked);
            Assert.IsTrue(infiniteOption.IsChecked);
            Assert.IsTrue(Control<ToggleButton>(window, "StayCompanionVisibleToggle").IsChecked);
            oneSeriesOption.IsChecked = true;
            Assert.AreEqual(ManualReviewMode.Series, Store.GetSettings().ClickReviewMode);
            Control<RadioButton>(window, "SettingsCompanionTab").IsChecked = true;
            Control<ToggleButton>(window, "StayCompanionVisibleToggle").IsChecked = false;
            Assert.IsTrue(Store.GetSettings().AutoHideCompanionAfterSeries);
            Control<Button>(window, "NavigationHomeButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            var nextPresentationAt = session.NextPresentationAt;
            Control<Button>(window, "PresentReviewButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(session.IsSeriesActive);
            Assert.AreEqual(2L, session.SeriesTarget);
            Assert.AreEqual(nextPresentationAt, session.NextPresentationAt);

            var abandonedPrompt = GetVisiblePrompt();
            Assert.AreEqual("1/2", Control<TextBlock>(abandonedPrompt, "ReviewCounterTextBlock").Text);
            abandonedPrompt.Close();
            PumpUntil(() =>
                !session.IsSeriesActive
                && !session.IsManualPresentationInProgress
                && !abandonedPrompt.IsVisible);
            Assert.AreEqual(0L, session.QuestionsPresentedInSeries);

            Control<Button>(window, "PresentReviewButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(session.IsSeriesActive);
            var manualPrompt = GetVisiblePrompt();
            Assert.AreEqual("1/2", Control<TextBlock>(manualPrompt, "ReviewCounterTextBlock").Text);
            CompleteReview(manualPrompt);
            PumpUntil(() => !manualPrompt.IsVisible);
            if (session.IsSeriesActive)
            {
                var nextManualPrompt = GetVisiblePrompt();
                CompleteReview(nextManualPrompt);
                PumpUntil(() => !nextManualPrompt.IsVisible);
            }

            PumpUntil(() => !companion.IsVisible);
            Assert.IsFalse(session.IsSeriesActive);

            Control<Button>(window, "NavigationSettingsButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<RadioButton>(window, "SettingsReviewsTab").IsChecked = true;
            infiniteOption.IsChecked = true;
            Assert.AreEqual(ManualReviewMode.Infinite, Store.GetSettings().ClickReviewMode);
            Control<RadioButton>(window, "SettingsCompanionTab").IsChecked = true;
            Control<ToggleButton>(window, "StayCompanionVisibleToggle").IsChecked = true;
            Control<Button>(window, "NavigationHomeButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Control<Button>(window, "PresentReviewButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsTrue(session.IsManualInfiniteReview);
            var firstInfinitePrompt = GetVisiblePrompt();
            var firstCounter = Control<TextBlock>(firstInfinitePrompt, "ReviewCounterTextBlock");
            Assert.AreEqual(Visibility.Collapsed, firstCounter.Visibility);
            CompleteReview(firstInfinitePrompt);
            PumpUntil(() => !firstInfinitePrompt.IsVisible);

            var secondInfinitePrompt = GetVisiblePrompt();
            var secondCounter = Control<TextBlock>(secondInfinitePrompt, "ReviewCounterTextBlock");
            Assert.AreEqual("2", secondCounter.Text);
            Assert.AreEqual(Visibility.Visible, secondCounter.Visibility);
            var cardsInInfiniteCycle = new HashSet<string>(StringComparer.Ordinal)
            {
                firstInfinitePrompt.CardId,
                secondInfinitePrompt.CardId
            };
            Assert.HasCount(2, cardsInInfiniteCycle);
            CompleteReview(secondInfinitePrompt);
            PumpUntil(() => !secondInfinitePrompt.IsVisible);

            var thirdInfinitePrompt = GetVisiblePrompt();
            Assert.IsTrue(cardsInInfiniteCycle.Add(thirdInfinitePrompt.CardId));
            CompleteReview(thirdInfinitePrompt);
            PumpUntil(() => !thirdInfinitePrompt.IsVisible);

            var wrappedInfinitePrompt = GetVisiblePrompt();
            Assert.Contains(wrappedInfinitePrompt.CardId, cardsInInfiniteCycle);
            var wrappedCounter = Control<TextBlock>(wrappedInfinitePrompt, "ReviewCounterTextBlock");
            Assert.AreEqual("4", wrappedCounter.Text);
            Assert.AreEqual(Visibility.Visible, wrappedCounter.Visibility);
            var wrappedCardId = wrappedInfinitePrompt.CardId;
            wrappedInfinitePrompt.Close();
            PumpUntil(() => !session.IsManualInfiniteReview && !wrappedInfinitePrompt.IsVisible);
            Assert.IsTrue(wrappedInfinitePrompt.HasReviewEvent);
            Assert.IsNull(wrappedInfinitePrompt.RecordedOutcome);
            Assert.AreEqual(Visibility.Collapsed, wrappedCounter.Visibility);

            ClickCompanion();
            PumpUntil(() => wrappedInfinitePrompt.IsVisible);
            Assert.AreSame(wrappedInfinitePrompt, GetVisiblePrompt());
            Assert.AreEqual(wrappedCardId, wrappedInfinitePrompt.CardId);
            ClickCompanion();
            Assert.IsFalse(wrappedInfinitePrompt.IsVisible);
            ClickCompanion();
            PumpUntil(() => wrappedInfinitePrompt.IsVisible);
            Control<Button>(wrappedInfinitePrompt, "CloseBubbleButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.IsFalse(wrappedInfinitePrompt.IsVisible);
            Assert.IsTrue(wrappedInfinitePrompt.HasReviewEvent);
            ClickCompanion();
            PumpUntil(() => wrappedInfinitePrompt.IsVisible);

            Control<Button>(wrappedInfinitePrompt, "AnotherQuestionButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            PumpUntil(() =>
                wrappedInfinitePrompt.CardId != wrappedCardId
                && wrappedInfinitePrompt.HasReviewEvent);
            wrappedInfinitePrompt.CloseIfOpen();
            PumpUntil(() =>
                !session.IsManualPresentationInProgress && !wrappedInfinitePrompt.IsVisible);

            Control<Button>(window, "PresentReviewButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var restartedInfinitePrompt = GetVisiblePrompt();
            Assert.AreEqual(
                Visibility.Collapsed,
                Control<TextBlock>(restartedInfinitePrompt, "ReviewCounterTextBlock").Visibility);
            restartedInfinitePrompt.CloseIfOpen();
            PumpUntil(() => !session.IsManualInfiniteReview && !restartedInfinitePrompt.IsVisible);

            Control<Button>(window, "PauseButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var pausedNextPresentationAt = session.NextPresentationAt;
            ClickCompanion();
            var pausedPrompt = GetVisiblePrompt();
            Assert.IsFalse(session.IsActive);
            Assert.IsTrue(session.IsManualPresentationInProgress);
            Assert.IsTrue(session.IsManualInfiniteReview);
            CompleteReview(pausedPrompt);
            PumpUntil(() => !pausedPrompt.IsVisible && !session.IsManualPresentationInProgress);
            var nextPausedInfinitePrompt = GetVisiblePrompt();
            Assert.IsTrue(session.IsManualInfiniteReview);
            Assert.IsFalse(session.IsActive);
            nextPausedInfinitePrompt.CloseIfOpen();
            PumpUntil(() =>
                !session.IsManualInfiniteReview && !nextPausedInfinitePrompt.IsVisible);
            Assert.IsFalse(session.IsActive);
            Assert.AreEqual(pausedNextPresentationAt, session.NextPresentationAt);
        }
        finally
        {
            window?.Close();
            Store.SaveSettings(originalSettings);
            UiResources.SetLanguage(previousLanguage);
        }

        ReviewPromptWindow GetVisiblePrompt()
        {
            ReviewPromptWindow? prompt = null;
            PumpUntil(() =>
            {
                prompt = Application.Current.Windows.OfType<ReviewPromptWindow>()
                    .SingleOrDefault(candidate => !candidate.IsPreview && candidate.IsVisible);
                return prompt is not null && prompt.HasReviewEvent;
            });
            return prompt!;
        }

        void ClickCompanion() =>
            typeof(MainWindow).GetMethod(
                "CompanionWindow_ClickRequested",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(window, null);

        void CompleteReview(ReviewPromptWindow prompt)
        {
            PumpUntil(() => prompt.HasReviewEvent);
            Control<Button>(prompt, "RevealAnswerButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Control<Button>(prompt, "GoodButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    private sealed class CompanionTestClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan amount) => _now += amount;
    }
}
