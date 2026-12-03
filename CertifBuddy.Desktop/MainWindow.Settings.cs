using System.Globalization;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _isRefreshingPreferences = true;
    private readonly ObservableCollection<DailyReviewSlotInput> _dailyReviewSlotInputs = [];
    private string _reviewScheduleSummary = string.Empty;

    private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        CheckForUpdatesButton.IsEnabled = false;
        UpdateCheckingText.Visibility = Visibility.Visible;
        try
        {
            await _checkForUpdates();
        }
        finally
        {
            UpdateCheckingText.Visibility = Visibility.Collapsed;
            CheckForUpdatesButton.IsEnabled = true;
        }
    }

    private void ReviewSettings_LostFocus(object sender, RoutedEventArgs e) =>
        SaveReviewSettings();

    private void SaveReviewSettings()
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var useFixedSchedule = FixedScheduleRadioButton.IsChecked == true;
        var slots = new List<DailyReviewSlot>();
        if (useFixedSchedule)
        {
            foreach (var input in _dailyReviewSlotInputs)
            {
                if (!ReviewSettingsInput.TryParseSlot(input.TimeText, input.QuestionsText, out var slot)
                    || slot is null || slots.Any(existing => existing.Time == slot.Time))
                {
                    ShowReviewScheduleValidation("InvalidDailySchedule");
                    return;
                }

                slots.Add(slot);
            }

            if (slots.Count == 0)
            {
                ShowReviewScheduleValidation("InvalidDailySchedule");
                return;
            }
        }

        var questionsPerSeries = 0L;
        var intervalMinutes = 0;
        if (!useFixedSchedule && !ReviewSettingsInput.TryParse(
                    QuestionsPerSeriesTextBox.Text,
                    IntervalMinutesTextBox.Text,
                    out questionsPerSeries,
                    out intervalMinutes))
        {
            ShowReviewScheduleValidation("InvalidReviewSettingsMessage");
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            var updated = settings with
            {
                IntervalSeconds = useFixedSchedule ? settings.IntervalSeconds : intervalMinutes * 60,
                QuestionsPerSeries = useFixedSchedule ? settings.QuestionsPerSeries : questionsPerSeries,
                UseFixedSchedule = useFixedSchedule,
                DailyReviewSlots = useFixedSchedule
                    ? slots.OrderBy(slot => slot.Time).ToArray()
                    : settings.DailyReviewSlots
            };
            if (updated.IntervalSeconds != settings.IntervalSeconds
                || updated.QuestionsPerSeries != settings.QuestionsPerSeries
                || updated.UseFixedSchedule != settings.UseFixedSchedule
                || !(updated.DailyReviewSlots ?? []).SequenceEqual(settings.DailyReviewSlots ?? []))
            {
                _localStore.SaveSettings(updated);
                _assistantSession.SetInterval(TimeSpan.FromSeconds(updated.IntervalSeconds));
                _assistantSession.SetQuestionsPerSeries(updated.QuestionsPerSeries);
                _assistantSession.SetSchedule(updated.UseFixedSchedule, updated.DailyReviewSlots ?? []);
            }

            ReviewScheduleValidationText.Visibility = Visibility.Collapsed;
            _reviewScheduleSummary = CreateReviewScheduleSummary(updated);
            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
    }

    private void ShowReviewScheduleValidation(string resourceKey)
    {
        ReviewScheduleValidationText.Text = Text(resourceKey);
        ReviewScheduleValidationText.Visibility = Visibility.Visible;
    }

    private void InvitationSettings_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        if (!ReviewSettingsInput.TryParseSnoozeMinutes(
                ReviewSnoozeMinutesTextBox.Text,
                out var snoozeMinutes))
        {
            InvitationSettingsValidationText.Text = Text("InvalidReviewSnoozeMinutes");
            InvitationSettingsValidationText.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            if (settings.ReviewSnoozeMinutes != snoozeMinutes)
            {
                _localStore.SaveSettings(settings with { ReviewSnoozeMinutes = snoozeMinutes });
            }
            _reviewSnoozeMinutes = snoozeMinutes;
            InvitationSettingsValidationText.Visibility = Visibility.Collapsed;
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
    }

    private void ScheduleMode_Changed(object sender, RoutedEventArgs e)
    {
        if (IntervalSettingsPanel is null || FixedSchedulePanel is null)
        {
            return;
        }

        var fixedSchedule = FixedScheduleRadioButton.IsChecked == true;
        IntervalSettingsPanel.Visibility = fixedSchedule ? Visibility.Collapsed : Visibility.Visible;
        FixedSchedulePanel.Visibility = fixedSchedule ? Visibility.Visible : Visibility.Collapsed;
        SaveReviewSettings();
    }

    private void AddScheduleSlot_Click(object sender, RoutedEventArgs e)
    {
        _dailyReviewSlotInputs.Add(new DailyReviewSlotInput());
        SaveReviewSettings();
    }

    private void RemoveScheduleSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DailyReviewSlotInput slot })
        {
            _dailyReviewSlotInputs.Remove(slot);
            SaveReviewSettings();
        }
    }

    private void UiLanguageComboBox_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences
            || UiLanguageComboBox.SelectedValue is not string language
            || language is not ("fr" or "en"))
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { UiLanguage = language });
            _uiLanguage = language;
            UiResources.SetLanguage(language);
            UpdateNavigation(_currentPage);
            _reviewScheduleSummary = CreateReviewScheduleSummary(settings);
            HomeReviewSummary.Text = _reviewScheduleSummary;
            RefreshAvatarSelectionStatus();
            RefreshAvatarSizeAccessibility();
            RefreshAssistantControls();
            RefreshPackageList();
            if (_currentPage == MainPage.Statistics)
            {
                RefreshStatisticsTimeline();
            }
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            _isRefreshingPreferences = true;
            try
            {
                UiLanguageComboBox.SelectedValue = _uiLanguage;
            }
            finally
            {
                _isRefreshingPreferences = false;
            }
        }
    }

    private void UiThemeOption_Checked(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences
            || sender is not RadioButton { Tag: string theme }
            || !ThemePreference.IsValid(theme))
        {
            return;
        }

        AppSettings? settings = null;
        try
        {
            settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { UiTheme = theme });
            MagellanTheme.SetPreference(theme);
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            if (settings is not null)
            {
                _isRefreshingPreferences = true;
                try
                {
                    SelectUiThemeOption(settings.UiTheme);
                }
                finally
                {
                    _isRefreshingPreferences = false;
                }
            }
        }
    }

    private void SelectUiThemeOption(string theme)
    {
        UiThemeSystemOption.IsChecked = theme == ThemePreference.System;
        UiThemeLightOption.IsChecked = theme == ThemePreference.Light;
        UiThemeDarkOption.IsChecked = theme == ThemePreference.Dark;
    }

    // Chart colours are computed in code, so they are rebuilt when the colour scheme changes.
    private void MagellanTheme_Changed(object? sender, EventArgs e)
    {
        if (_currentPage == MainPage.Statistics)
        {
            RefreshStatistics();
        }
    }

    private void RefreshAssistantPreferences()
    {
        try
        {
            _isRefreshingPreferences = true;
            var settings = _localStore.GetSettings();
            _reviewSnoozeMinutes = settings.ReviewSnoozeMinutes;
            _pauseDuringTeamsMeetings = settings.PauseDuringTeamsMeetings;
            _keepCompanionVisibleAfterSeries = !settings.AutoHideCompanionAfterSeries;
            _clickReviewMode = settings.ClickReviewMode;
            _companionWanderingEnabled = settings.CompanionWanderingEnabled;
            _companionWindow.IsWanderingEnabled = _companionWanderingEnabled;
            RefreshReviewScheduleForm(settings);
            ReviewSnoozeMinutesTextBox.Text = settings.ReviewSnoozeMinutes
                .ToString(CultureInfo.InvariantCulture);
            UiLanguageComboBox.SelectedValue = settings.UiLanguage;
            SelectUiThemeOption(settings.UiTheme);
            ManualQuestionRadioButton.IsChecked = settings.ClickReviewMode == ManualReviewMode.OneQuestion;
            ManualSeriesRadioButton.IsChecked = settings.ClickReviewMode == ManualReviewMode.Series;
            ManualInfiniteRadioButton.IsChecked = settings.ClickReviewMode == ManualReviewMode.Infinite;
            PauseDuringTeamsMeetingsToggle.IsChecked = settings.PauseDuringTeamsMeetings;
            StayCompanionVisibleToggle.IsChecked = _keepCompanionVisibleAfterSeries;
            LaunchAtStartupToggle.IsChecked = settings.LaunchAtStartup;
            RefreshCompanionWanderingToggle();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
        finally
        {
            _isRefreshingPreferences = false;
        }
    }

    private void RefreshReviewScheduleForm(AppSettings settings)
    {
        QuestionsPerSeriesTextBox.Text = settings.QuestionsPerSeries
            .ToString(CultureInfo.InvariantCulture);
        IntervalMinutesTextBox.Text = (settings.IntervalSeconds / 60)
            .ToString(CultureInfo.InvariantCulture);
        DailyScheduleItems.ItemsSource = _dailyReviewSlotInputs;
        _dailyReviewSlotInputs.Clear();
        foreach (var slot in settings.DailyReviewSlots ?? [])
        {
            _dailyReviewSlotInputs.Add(new DailyReviewSlotInput
            {
                TimeText = slot.Time.ToString("HH:mm", CultureInfo.InvariantCulture),
                QuestionsText = slot.Questions.ToString(CultureInfo.InvariantCulture)
            });
        }

        FixedScheduleRadioButton.IsChecked = settings.UseFixedSchedule;
        IntervalRadioButton.IsChecked = !settings.UseFixedSchedule;
        ScheduleMode_Changed(this, new RoutedEventArgs());
        ReviewScheduleValidationText.Visibility = Visibility.Collapsed;
        _reviewScheduleSummary = CreateReviewScheduleSummary(settings);
        HomeReviewSummary.Text = _reviewScheduleSummary;
    }

    private string CreateReviewScheduleSummary(AppSettings settings)
    {
        if (!settings.UseFixedSchedule)
        {
            return UiText.Format(
                "IntervalScheduleSummary",
                _uiLanguage,
                settings.IntervalSeconds / 60,
                settings.QuestionsPerSeries);
        }

        var slots = settings.DailyReviewSlots ?? [];
        return slots.Count == 0
            ? Text("NoDailyScheduleConfigured")
            : UiText.Format(
                "DailyScheduleSummary",
                _uiLanguage,
                string.Join(", ", slots
                    .OrderBy(slot => slot.Time)
                    .Select(slot => UiText.Format(
                        "DailyScheduleSummarySlot",
                        _uiLanguage,
                        slot.Time.ToString("HH:mm", CultureInfo.CurrentCulture),
                        slot.Questions))));
    }

    private void ShowSettingsStorageError(LocalStorageException exception)
    {
        StorageErrorDialog.Show(this, "PreferencesFailure", exception);
    }

    private void LaunchAtStartup_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var enabled = LaunchAtStartupToggle.IsChecked == true;
        AppSettings? previous = null;
        try
        {
            previous = _localStore.GetSettings();
            _localStore.SaveSettings(previous with { LaunchAtStartup = enabled });
            _startupRegistration?.Apply(enabled);
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            if (previous is not null)
            {
                _isRefreshingPreferences = true;
                try
                {
                    LaunchAtStartupToggle.IsChecked = previous.LaunchAtStartup;
                }
                finally
                {
                    _isRefreshingPreferences = false;
                }
            }
        }
        catch (StartupRegistrationException exception)
        {
            var rollbackSucceeded = false;
            try
            {
                _localStore.SaveSettings(previous!);
                rollbackSucceeded = true;
            }
            catch (LocalStorageException storageException)
            {
                ShowSettingsStorageError(storageException);
            }

            if (rollbackSucceeded)
            {
                _isRefreshingPreferences = true;
                try
                {
                    LaunchAtStartupToggle.IsChecked = previous!.LaunchAtStartup;
                }
                finally
                {
                    _isRefreshingPreferences = false;
                }
            }

            MessageBox.Show(
                $"{Text("StartupRegistrationFailure")}{Environment.NewLine}"
                + UiText.Format("StorageDiagnostic", _uiLanguage, exception.Message),
                Text("ApplicationTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void PauseDuringTeamsMeetings_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var enabled = PauseDuringTeamsMeetingsToggle.IsChecked == true;
        AppSettings? settings = null;
        try
        {
            settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { PauseDuringTeamsMeetings = enabled });
            _pauseDuringTeamsMeetings = enabled;
            if (enabled)
            {
                await RefreshTeamsMeetingAsync();
            }
            else
            {
                TeamsDetectionStatus.Visibility = Visibility.Collapsed;
                ApplyTeamsMeetingState(false);
            }
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            if (settings is not null)
            {
                _isRefreshingPreferences = true;
                try
                {
                    PauseDuringTeamsMeetingsToggle.IsChecked = settings.PauseDuringTeamsMeetings;
                }
                finally
                {
                    _isRefreshingPreferences = false;
                }
            }
        }
    }

    private void ManualReviewMode_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences
            || ManualQuestionRadioButton is null
            || ManualSeriesRadioButton is null
            || ManualInfiniteRadioButton is null)
        {
            return;
        }

        var clickReviewMode = ManualInfiniteRadioButton.IsChecked == true
            ? ManualReviewMode.Infinite
            : ManualSeriesRadioButton.IsChecked == true
                ? ManualReviewMode.Series
                : ManualReviewMode.OneQuestion;
        try
        {
            var settings = _localStore.GetSettings();
            if (settings.ClickReviewMode != clickReviewMode)
            {
                _localStore.SaveSettings(settings with { ClickReviewMode = clickReviewMode });
            }

            _clickReviewMode = clickReviewMode;
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }

    private void StayCompanionVisible_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var enabled = StayCompanionVisibleToggle.IsChecked == true;
        AppSettings? settings = null;
        try
        {
            settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { AutoHideCompanionAfterSeries = !enabled });
            _keepCompanionVisibleAfterSeries = enabled;
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            if (settings is not null)
            {
                _isRefreshingPreferences = true;
                RefreshAssistantPreferences();
            }
        }
    }
}
