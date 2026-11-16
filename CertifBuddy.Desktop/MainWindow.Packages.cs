using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private readonly PackageImportFileReader _packageImportFileReader = new();
    private PackageListItem[] _packageItems = [];
    private HashSet<string> _reviewPackageIds = new(StringComparer.Ordinal);
    private bool _isRefreshingPackages;
    private bool _showOnlySelectedReviewPackages;
    private string? _activePackageId;

    private void ImportPackage_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new OpenFileDialog
        {
            Title = Text("SelectImportFileTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".bdeck",
            CheckFileExists = true,
            Multiselect = false
        };

        if (fileDialog.ShowDialog(this) != true)
        {
            return;
        }

        ImportedPackage package;
        try
        {
            package = _packageImportFileReader.Read(fileDialog.FileName, _uiLanguage);
        }
        catch (PackageImportException exception)
        {
            MessageBox.Show(
                UiText.TranslateImportError(exception.Message, _uiLanguage),
                Text("ImportFailedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (package.Uid is not null)
        {
            ImportDeckV2(package);
            return;
        }

        var previewWindow = new ImportPreviewWindow(package) { Owner = this };
        if (previewWindow.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var records = previewWindow.ImportRecords;
            _localStore.CreatePackage(records.Package, records.Cards, records.ImportedAt);
            RefreshPackageList(records.Package.Id);
            MessageBox.Show(
                UiText.Format(
                    "ImportCompletedMessage",
                    _uiLanguage,
                    records.Package.Name,
                    records.Cards.Count),
                Text("ImportCompletedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageSaveFailed", exception);
        }
    }

    private void ImportDeckV2(ImportedPackage package)
    {
        PackageImportRecords records;
        DeckImportChangeSummary changes;
        try
        {
            records = package.CreateRecords(package.Title, DateTimeOffset.UtcNow);
            changes = _localStore.PreviewDeckImport(records);
        }
        catch (ArgumentException exception)
        {
            MessageBox.Show(
                this,
                exception.Message,
                Text("ImportFailedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageSaveFailed", exception);
            return;
        }

        var previewWindow = new DeckImportPreviewWindow(package.Title, changes)
        {
            Owner = this
        };
        if (previewWindow.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var applied = _localStore.ApplyDeckImport(records);
            RefreshPackageList(records.Package.Id);
            MessageBox.Show(
                this,
                UiText.Format(
                    "DeckImportCompletedMessage",
                    _uiLanguage,
                    records.Package.Name,
                    applied.Added,
                    applied.Modified,
                    applied.Removed),
                Text("ImportCompletedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "PackageSaveFailed", exception);
        }
    }

    private void PackagesList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPackages)
        {
            return;
        }

        RefreshStatistics();
    }

    private void PackagesSearchTextBox_TextChanged(object sender, TextChangedEventArgs e) =>
        RefreshVisiblePackageItems();

    private void SelectedPackagesFilter_Click(object sender, RoutedEventArgs e)
    {
        _showOnlySelectedReviewPackages = !_showOnlySelectedReviewPackages;
        RefreshVisiblePackageItems();
    }

    private void ManageQuestions_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is not { } selectedPackage)
        {
            return;
        }

        var window = new PackageQuestionsWindow(_localStore, selectedPackage.Package, _uiLanguage)
        {
            Owner = this
        };
        window.CardsChanged += (_, _) => RefreshPackageList(selectedPackage.Package.Id);
        window.CardDeleted += cardId =>
        {
            if (_activePromptWindow?.CardId == cardId)
            {
                _activePromptWindow.CloseAfterCardDeletion();
            }
        };
        window.ShowDialog();
    }

    private void ToggleReviewPackage_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is not { } selectedPackage
            || (selectedPackage.CardCount == 0
                && !_reviewPackageIds.Contains(selectedPackage.Package.Id)))
        {
            return;
        }

        UpdateReviewPackageSelection(selectedPackage, removeOnly: false);
    }

    private void RemoveReviewPackageTag_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is { } selectedPackage)
        {
            UpdateReviewPackageSelection(selectedPackage, removeOnly: true);
        }
    }

    private void PackageFrequencies_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var settings = _localStore.GetSettings();
            var selectedIds = GetConfiguredReviewPackageIds(settings).ToArray();
            var packages = _packageItems
                .Where(item => selectedIds.Contains(item.Summary.Package.Id, StringComparer.Ordinal))
                .Select(item => item.Summary.Package)
                .ToArray();
            if (packages.Length < 2)
            {
                return;
            }

            var window = new PackageFrequencyWindow(packages, settings.ReviewPackagePercentages)
            {
                Owner = this
            };
            if (window.ShowDialog() == true)
            {
                _localStore.SaveSettings(_localStore.GetSettings() with
                {
                    ReviewPackagePercentages = window.Percentages
                });
                RefreshPackageList();
            }
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageSelectionNotSaved", exception);
        }
    }

    private void UpdateReviewPackageSelection(PackageSummary selectedPackage, bool removeOnly)
    {
        try
        {
            var settings = _localStore.GetSettings();
            var reviewPackageIds = GetConfiguredReviewPackageIds(settings).ToList();
            var isAlreadySelected = reviewPackageIds.Remove(selectedPackage.Package.Id);
            if (removeOnly && !isAlreadySelected)
            {
                RefreshPackageList();
                return;
            }

            if (!isAlreadySelected)
            {
                if (reviewPackageIds.Count >= 100)
                {
                    MessageBox.Show(this, Text("PackageFrequencyLimit"), Text("PackageFrequencies"),
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                reviewPackageIds.Add(selectedPackage.Package.Id);
            }

            var activePackageId = settings.ActivePackageId;
            if (!isAlreadySelected)
            {
                activePackageId = selectedPackage.Package.Id;
            }
            else if (activePackageId == selectedPackage.Package.Id)
            {
                activePackageId = reviewPackageIds.FirstOrDefault();
            }

            var hasReviewablePackage = _packageItems.Any(item =>
                item.Summary.CardCount > 0
                && reviewPackageIds.Contains(item.Summary.Package.Id, StringComparer.Ordinal));
            var assistantEnabled = settings.AssistantEnabled && hasReviewablePackage;
            _localStore.SaveSettings(settings with
            {
                ActivePackageId = activePackageId,
                AssistantEnabled = assistantEnabled,
                ReviewPackageIds = reviewPackageIds,
                ReviewPackagePercentages = settings.ReviewPackagePercentages is null || reviewPackageIds.Count == 0
                    ? null : PackageReviewFrequency.CreateEqual(reviewPackageIds)
            });
            if (settings.AssistantEnabled && !assistantEnabled)
            {
                _reviewTimer.Stop();
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                _activePromptWindow?.CloseIfOpen();
            }

            RefreshPackageList(selectedPackage.Package.Id);
            RefreshScheduledReviewInvitation();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageSelectionNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id);
        }
    }

    private async void ExportPackage_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is not { } selectedPackage)
        {
            return;
        }

        var fileDialog = new SaveFileDialog
        {
            Title = Text("PackageExportSaveTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".json",
            FileName = $"certif-buddy-{string.Join("_", selectedPackage.Package.Name.Split(Path.GetInvalidFileNameChars()))}.json",
            AddExtension = true,
            OverwritePrompt = true,
            ValidateNames = true
        };
        if (fileDialog.ShowDialog(this) != true)
        {
            return;
        }

        var button = sender as Button;
        try
        {
            if (button is not null)
            {
                button.IsEnabled = false;
            }

            var package = _localStore.GetPackage(selectedPackage.Package.Id);
            if (package is null)
            {
                MessageBox.Show(this, Text("PackageMissing"), Text("PackageExportFailedTitle"),
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                RefreshPackageList();
                return;
            }

            var json = PackageExportSerializer.Serialize(package, _localStore.GetCards(package.Id));
            await File.WriteAllBytesAsync(fileDialog.FileName, json);
            MessageBox.Show(
                this,
                UiText.Format("PackageExportSavedMessage", _uiLanguage, Environment.NewLine, fileDialog.FileName),
                Text("PackageExportSavedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageNotExported", exception);
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or System.Security.SecurityException
            or PackageImportException)
        {
            var detail = exception is PackageImportException
                ? UiText.TranslateImportError(exception.Message, _uiLanguage)
                : exception.Message;
            MessageBox.Show(
                this,
                UiText.Format("PackageExportFailedMessage", _uiLanguage, detail),
                Text("PackageExportFailedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            if (button is not null)
            {
                button.IsEnabled = true;
            }
        }
    }

    private void RenamePackage_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is not { } selectedPackage)
        {
            return;
        }

        var editor = new PackageRenameWindow(selectedPackage.Package.Name, _uiLanguage) { Owner = this };
        if (editor.ShowDialog() != true)
        {
            return;
        }

        try
        {
            if (!_localStore.RenamePackage(selectedPackage.Package.Id, editor.PackageName))
            {
                MessageBox.Show(
                    Text("PackageMissing"),
                    Text("RenameFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList(selectedPackage.Package.Id);
                return;
            }

            RefreshPackageList(selectedPackage.Package.Id);
        }
        catch (ArgumentException exception)
        {
            MessageBox.Show(
                TranslatePackageNameError(exception),
                Text("PackageNameInvalid"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageNotRenamed", exception);
        }
    }

    private void DeletePackage_Click(object sender, RoutedEventArgs e)
    {
        if (PackageFromAction(sender) is not { } selectedPackage)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            this,
            UiText.Format("ConfirmDeleteMessage", _uiLanguage, selectedPackage.Package.Name),
            Text("ConfirmDeleteTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            var reviewPackageIds = GetConfiguredReviewPackageIds(settings)
                .Where(packageId => packageId != selectedPackage.Package.Id)
                .ToArray();
            var hasReviewablePackage = _packageItems.Any(item =>
                item.Summary.Package.Id != selectedPackage.Package.Id
                && item.Summary.CardCount > 0
                && reviewPackageIds.Contains(item.Summary.Package.Id, StringComparer.Ordinal));
            var shouldPauseAssistant = settings.AssistantEnabled && !hasReviewablePackage;
            var deletesPromptCard = _activePromptWindow is { } promptWindow
                && _localStore.GetCards(selectedPackage.Package.Id)
                    .Any(card => card.Id == promptWindow.CardId);
            if (shouldPauseAssistant)
            {
                _reviewTimer.Stop();
                _assistantSession.Pause();
                _presentedCardIds.Clear();
            }

            if (shouldPauseAssistant || deletesPromptCard)
            {
                _activePromptWindow?.CloseIfOpen();
                RefreshAssistantControls();
            }

            if (!_localStore.DeletePackage(selectedPackage.Package.Id))
            {
                MessageBox.Show(
                    Text("PackageMissing"),
                    Text("DeleteFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList();
                RefreshScheduledReviewInvitation();
                return;
            }

            RefreshPackageList();
            RefreshScheduledReviewInvitation();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageNotDeleted", exception);
        }
    }

    private void DownloadImportTemplate_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new SaveFileDialog
        {
            Title = Text("TemplateSaveTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".json",
            FileName = Text("TemplateFileName"),
            AddExtension = true,
            OverwritePrompt = true,
            ValidateNames = true
        };

        if (fileDialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            File.WriteAllText(
                fileDialog.FileName,
                PackageImportTemplate.CreateJson(),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            MessageBox.Show(
                UiText.Format(
                    "TemplateSavedMessage",
                    _uiLanguage,
                    Environment.NewLine,
                    fileDialog.FileName),
                Text("TemplateSavedTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (IOException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (UnauthorizedAccessException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (ArgumentException exception)
        {
            ShowTemplateSaveError(exception);
        }
        catch (System.Security.SecurityException exception)
        {
            ShowTemplateSaveError(exception);
        }
    }

    private void ShowTemplateSaveError(Exception exception)
    {
        MessageBox.Show(
            UiText.Format("TemplateSaveFailed", _uiLanguage, exception.Message),
            Text("SaveErrorTitle"),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void RefreshPackageList(string? preferredPackageId = null)
    {
        try
        {
            _isRefreshingPackages = true;
            var summaries = _localStore.GetPackageSummaries();
            var settings = _localStore.GetSettings();
            var activePackageId = settings.ActivePackageId;
            var previouslyBrowsedPackageId = SelectedPackage?.Package.Id;
            _activePackageId = activePackageId;
            _reviewPackageIds = new HashSet<string>(
                GetConfiguredReviewPackageIds(settings),
                StringComparer.Ordinal);
            var packageItems = summaries
                .Select(summary =>
                {
                    var isSelectedForReview = _reviewPackageIds.Contains(summary.Package.Id);
                    return new PackageListItem(
                        summary,
                        UiText.Format("PackageLastModified", _uiLanguage,
                            summary.Package.UpdatedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)),
                        isSelectedForReview ? Text("ReviewPackageSelected") : string.Empty,
                        isSelectedForReview ? "\uE73E" : "\uE710",
                        Text(isSelectedForReview
                            ? "RemovePackageFromReviews"
                            : "AddPackageToReviews"),
                        summary.CardCount > 0 || isSelectedForReview,
                        isSelectedForReview);
                })
                .ToArray();
            _packageItems = packageItems;
            SelectedReviewPackageTags.ItemsSource = packageItems
                .Where(item => item.IsSelectedForReview)
                .ToArray();
            PackageFrequenciesButton.Visibility = _reviewPackageIds.Count >= 2
                ? Visibility.Visible : Visibility.Collapsed;
            PackageFrequenciesButton.IsEnabled = _reviewPackageIds.Count <= 100;
            RefreshVisiblePackageItems(preferredPackageId ?? previouslyBrowsedPackageId);
            RefreshStatisticsPackageOptions(summaries);
            RefreshStatistics();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageListNotLoaded", exception);
            _packageItems = [];
            _reviewPackageIds.Clear();
            PackageFrequenciesButton.Visibility = Visibility.Collapsed;
            SelectedReviewPackageTags.ItemsSource = Array.Empty<PackageListItem>();
            PackagesList.ItemsSource = Array.Empty<PackageListItem>();
            PackagesList.SelectedItem = null;
            _activePackageId = null;
            UpdateSavedPackagesHeading();
            PackageListStatusText.Text = Text("PackageListNotLoaded");
            UpdateSelectedPackagesFilterButton();
            ClearStatisticsSummary();
            StatisticsSummaryErrorState.Visibility = Visibility.Visible;
            ClearStatisticsTimeline();
            StatisticsTimelineErrorState.Visibility = Visibility.Visible;
        }
        finally
        {
            _isRefreshingPackages = false;
        }

        RefreshAssistantControls();
    }

    private void RefreshVisiblePackageItems(string? preferredPackageId = null)
    {
        UpdateSavedPackagesHeading();
        var selectedPackageId = preferredPackageId ?? SelectedPackage?.Package.Id;
        var query = PackagesSearchTextBox.Text.Trim();
        var visibleItems = _packageItems
            .Where(item => !_showOnlySelectedReviewPackages
                || _reviewPackageIds.Contains(item.Summary.Package.Id))
            .Where(item => item.Summary.Package.Name.Contains(
                query,
                StringComparison.CurrentCultureIgnoreCase))
            .ToArray();

        PackagesList.ItemsSource = visibleItems;
        PackagesList.SelectedItem = visibleItems.FirstOrDefault(
            item => item.Summary.Package.Id == selectedPackageId)
            ?? visibleItems.FirstOrDefault(
                item => item.Summary.Package.Id == _activePackageId)
            ?? visibleItems.FirstOrDefault();
        PackageListStatusText.Text = _packageItems.Length == 0
            ? Text("NoPackagesAvailable")
            : visibleItems.Length == 0
                ? _showOnlySelectedReviewPackages && _reviewPackageIds.Count == 0
                    ? Text("NoReviewPackagesSelected")
                    : Text("NoPackagesMatchSearch")
                : string.Empty;
        UpdateSelectedPackagesFilterButton();
    }

    private void UpdateSavedPackagesHeading() =>
        SavedPackagesHeading.Text = $"{Text("SavedPackages")} ({_packageItems.Length})";

    private void UpdateSelectedPackagesFilterButton()
    {
        SelectedPackagesFilterButton.Content = Text(_showOnlySelectedReviewPackages
            ? "ShowAllPackages"
            : "ShowSelectedPackagesOnly");
        System.Windows.Automation.AutomationProperties.SetName(
            SelectedPackagesFilterButton,
            Text(_showOnlySelectedReviewPackages
                ? "ShowAllPackages"
                : "ShowSelectedPackagesOnly"));
        SelectedPackagesFilterButton.IsEnabled =
            _showOnlySelectedReviewPackages || _reviewPackageIds.Count > 0;
    }

    private static PackageSummary? PackageFromAction(object sender) =>
        ((sender as FrameworkElement)?.DataContext as PackageListItem)?.Summary;

    private static string[] GetConfiguredReviewPackageIds(AppSettings settings) =>
        settings.ReviewPackageIds?.ToArray()
        ?? (settings.ActivePackageId is { } activePackageId ? [activePackageId] : []);

    private void ShowPackageStorageError(string operationKey, LocalStorageException exception)
    {
        StorageErrorDialog.Show(this, operationKey, exception);
    }

    private string TranslatePackageNameError(ArgumentException exception) =>
        exception.Message.Contains("entre 1 et 100 caractères", StringComparison.Ordinal)
            ? Text("PackageNameValidation")
            : exception.Message;

    private PackageSummary? SelectedPackage =>
        (PackagesList.SelectedItem as PackageListItem)?.Summary;

    private PackageSummary[] SelectedReviewPackages =>
        _packageItems
            .Where(item => _reviewPackageIds.Contains(item.Summary.Package.Id)
                && item.Summary.CardCount > 0)
            .Select(item => item.Summary)
            .ToArray();

    private sealed record PackageListItem(
        PackageSummary Summary,
        string LastModifiedLabel,
        string ReviewPackageLabel,
        string ReviewPackageGlyph,
        string ReviewActionLabel,
        bool CanReview,
        bool IsSelectedForReview);
}
