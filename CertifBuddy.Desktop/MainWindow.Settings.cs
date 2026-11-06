using System.Globalization;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _isRefreshingPreferences;
    private readonly ObservableCollection<DailyReviewSlotInput> _dailyReviewSlotInputs = [];

    private void SaveInterval_Click(object sender, RoutedEventArgs e)
    {
        var useFixedSchedule = FixedScheduleRadioButton.IsChecked == true;
        var slots = new List<DailyReviewSlot>();
        if (useFixedSchedule)
        {
            foreach (var input in _dailyReviewSlotInputs)
            {
                if (!ReviewSettingsInput.TryParseSlot(input.TimeText, input.QuestionsText, out var slot)
                    || slot is null || slots.Any(existing => existing.Time == slot.Time))
                {
                    ShowInvalidSchedule();
                    return;
                }

                slots.Add(slot);
            }

            if (slots.Count == 0)
            {
                ShowInvalidSchedule();
                return;
            }
        }

        var questionsPerSeries = 0L;
        var intervalMinutes = 0;
        if (!ReviewSettingsInput.TryParseSnoozeMinutes(
                ReviewSnoozeMinutesTextBox.Text,
                out var snoozeMinutes)
            || (!useFixedSchedule && !ReviewSettingsInput.TryParse(
                    QuestionsPerSeriesTextBox.Text,
                    IntervalMinutesTextBox.Text,
                    out questionsPerSeries,
                    out intervalMinutes)))
        {
            MessageBox.Show(
                Text("InvalidReviewSettingsMessage"),
                Text("InvalidIntervalTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshAssistantPreferences();
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            var updated = settings with
            {
                IntervalSeconds = useFixedSchedule ? settings.IntervalSeconds : intervalMinutes * 60,
                QuestionsPerSeries = useFixedSchedule ? settings.QuestionsPerSeries : questionsPerSeries,
                ReviewSnoozeMinutes = snoozeMinutes,
                UseFixedSchedule = useFixedSchedule,
                DailyReviewSlots = useFixedSchedule
                    ? slots.OrderBy(slot => slot.Time).ToArray()
                    : settings.DailyReviewSlots
            };
            _localStore.SaveSettings(updated);
            _assistantSession.SetInterval(TimeSpan.FromSeconds(updated.IntervalSeconds));
            _assistantSession.SetQuestionsPerSeries(updated.QuestionsPerSeries);
            _assistantSession.SetSchedule(updated.UseFixedSchedule, updated.DailyReviewSlots ?? []);
            RefreshAssistantPreferences();
            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }

    private void ShowInvalidSchedule()
    {
        MessageBox.Show(this, Text("InvalidDailySchedule"), Text("InvalidIntervalTitle"),
            MessageBoxButton.OK, MessageBoxImage.Warning);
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
    }

    private void AddScheduleSlot_Click(object sender, RoutedEventArgs e)
    {
        _dailyReviewSlotInputs.Add(new DailyReviewSlotInput());
    }

    private void RemoveScheduleSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DailyReviewSlotInput slot })
        {
            _dailyReviewSlotInputs.Remove(slot);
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
            RefreshAssistantPreferences();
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

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { UiTheme = theme });
            MagellanTheme.SetPreference(theme);
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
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
            QuestionsPerSeriesTextBox.Text = settings.QuestionsPerSeries
                .ToString(CultureInfo.InvariantCulture);
            IntervalMinutesTextBox.Text = (settings.IntervalSeconds / 60)
                .ToString(CultureInfo.InvariantCulture);
            ReviewSnoozeMinutesTextBox.Text = settings.ReviewSnoozeMinutes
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
            UiLanguageComboBox.SelectedValue = settings.UiLanguage;
            SelectUiThemeOption(settings.UiTheme);
            PauseDuringTeamsMeetingsCheckBox.IsChecked = settings.PauseDuringTeamsMeetings;
            AutoHideCompanionAfterSeriesCheckBox.IsChecked = settings.AutoHideCompanionAfterSeries;
            LaunchAtStartupCheckBox.IsChecked = settings.LaunchAtStartup;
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

        var enabled = LaunchAtStartupCheckBox.IsChecked == true;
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
            RefreshAssistantPreferences();
        }
        catch (StartupRegistrationException exception)
        {
            try
            {
                _localStore.SaveSettings(previous!);
            }
            catch (LocalStorageException storageException)
            {
                ShowSettingsStorageError(storageException);
            }

            MessageBox.Show(
                $"{Text("StartupRegistrationFailure")}{Environment.NewLine}"
                + UiText.Format("StorageDiagnostic", _uiLanguage, exception.Message),
                Text("ApplicationTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshAssistantPreferences();
        }
    }

    private async void PauseDuringTeamsMeetings_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var enabled = PauseDuringTeamsMeetingsCheckBox.IsChecked == true;
        try
        {
            var settings = _localStore.GetSettings();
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
            RefreshAssistantPreferences();
        }
    }

    private void AutoHideCompanionAfterSeries_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        var enabled = AutoHideCompanionAfterSeriesCheckBox.IsChecked == true;
        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { AutoHideCompanionAfterSeries = enabled });
            _autoHideCompanionAfterSeries = enabled;
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }
}
