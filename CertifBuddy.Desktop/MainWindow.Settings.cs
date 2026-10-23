using System.Globalization;
using System.Windows;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _isRefreshingPreferences;

    private void SaveInterval_Click(object sender, RoutedEventArgs e)
    {
        if (!ReviewSettingsInput.TryParse(
                QuestionsPerSeriesTextBox.Text,
                IntervalMinutesTextBox.Text,
                out var questionsPerSeries,
                out var intervalMinutes))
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
            _localStore.SaveSettings(settings with
            {
                IntervalSeconds = intervalMinutes * 60,
                QuestionsPerSeries = questionsPerSeries
            });
            _assistantSession.SetInterval(TimeSpan.FromMinutes(intervalMinutes));
            _assistantSession.SetQuestionsPerSeries(questionsPerSeries);
            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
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

    private void RefreshAssistantPreferences()
    {
        try
        {
            _isRefreshingPreferences = true;
            var settings = _localStore.GetSettings();
            QuestionsPerSeriesTextBox.Text = settings.QuestionsPerSeries
                .ToString(CultureInfo.InvariantCulture);
            IntervalMinutesTextBox.Text = (settings.IntervalSeconds / 60)
                .ToString(CultureInfo.InvariantCulture);
            UiLanguageComboBox.SelectedValue = settings.UiLanguage;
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
}
