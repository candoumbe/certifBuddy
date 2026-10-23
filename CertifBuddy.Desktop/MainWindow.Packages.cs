using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private readonly PackageImportFileReader _packageImportFileReader = new();
    private bool _isRefreshingPackages;
    private string? _activePackageId;

    private void ImportPackage_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new OpenFileDialog
        {
            Title = Text("SelectImportFileTitle"),
            Filter = Text("ImportFileFilter"),
            DefaultExt = ".json",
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

        var previewWindow = new ImportPreviewWindow(package)
        {
            Owner = this
        };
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

    private void PackagesList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPackages)
        {
            return;
        }

        PackageNameTextBox.Text = SelectedPackage?.Package.Name ?? string.Empty;
        UpdatePackageActions();
        RefreshPackageCards(SelectedPackage);
        RefreshStatistics();
    }

    private void SetActivePackage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || selectedPackage.Package.Id == _activePackageId)
        {
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with
            {
                ActivePackageId = selectedPackage.Package.Id
            });
            RefreshPackageList(selectedPackage.Package.Id);
            RefreshAssistantControls();
            RefreshScheduledReviewInvitation();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageSelectionNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id);
        }
    }

    private void RenamePackage_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage)
        {
            return;
        }

        try
        {
            if (!_localStore.RenamePackage(selectedPackage.Package.Id, PackageNameTextBox.Text))
            {
                MessageBox.Show(
                    Text("PackageMissing"),
                    Text("RenameFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList();
                return;
            }

            RefreshPackageList();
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
        if (SelectedPackage is not { } selectedPackage)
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
            if (settings.ActivePackageId == selectedPackage.Package.Id)
            {
                _localStore.SaveSettings(settings with { AssistantEnabled = false });
                _assistantSession.Pause();
                _presentedCardIds.Clear();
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
                return;
            }

            RefreshPackageList();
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

    private void RefreshPackageList(
        string? preferredPackageId = null,
        string? preferredCardId = null)
    {
        try
        {
            _isRefreshingPackages = true;
            var summaries = _localStore.GetPackageSummaries();
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            var previouslyBrowsedPackageId = SelectedPackage?.Package.Id;
            _activePackageId = activePackageId;
            var packageItems = summaries
                .Select(summary => new PackageListItem(
                    summary,
                    summary.Package.Id == activePackageId ? Text("ActivePackageBadge") : string.Empty))
                .ToArray();
            PackagesList.ItemsSource = packageItems;
            PackagesList.SelectedItem = packageItems.FirstOrDefault(
                item => item.Summary.Package.Id
                    == (preferredPackageId ?? previouslyBrowsedPackageId))
                ?? packageItems.FirstOrDefault(
                    item => item.Summary.Package.Id == activePackageId)
                ?? packageItems.FirstOrDefault();
            PackageListStatusText.Text = packageItems.Length == 0
                ? Text("NoPackagesAvailable")
                : string.Empty;
            PackageActiveStatusText.Text = packageItems
                .FirstOrDefault(item => item.Summary.Package.Id == activePackageId) is { } activePackage
                ? UiText.Format(
                    "ActivePackageStatus",
                    _uiLanguage,
                    activePackage.Summary.Package.Name)
                : Text("NoActivePackageStatus");
            PackageNameTextBox.Text = SelectedPackage?.Package.Name ?? string.Empty;
            UpdatePackageActions();
            RefreshPackageCards(SelectedPackage, preferredCardId);
            RefreshStatisticsPackageOptions(summaries);
            RefreshStatistics();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("PackageListNotLoaded", exception);
            PackagesList.ItemsSource = Array.Empty<PackageListItem>();
            PackagesList.SelectedItem = null;
            _activePackageId = null;
            PackageListStatusText.Text = Text("PackageListNotLoaded");
            PackageActiveStatusText.Text = Text("NoActivePackageStatus");
            PackageNameTextBox.Clear();
            UpdatePackageActions();
            RefreshPackageCards(null);
            PackageStatisticsText.Text = Text("StatisticsNotLoaded");
            GlobalStatisticsText.Text = Text("StatisticsNotLoaded");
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

    private void UpdatePackageActions()
    {
        var selectedPackage = SelectedPackage;
        RenamePackageButton.IsEnabled = selectedPackage is not null;
        DeletePackageButton.IsEnabled = selectedPackage is not null;
        SetActivePackageButton.IsEnabled = selectedPackage is not null
            && selectedPackage.Package.Id != _activePackageId;
        AddCardButton.IsEnabled = selectedPackage is not null
            && selectedPackage.CardCount < PackageImportParser.MaximumCards;
        UpdatePackageCardActions();
    }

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

    private sealed record PackageListItem(PackageSummary Summary, string ActiveLabel);
}
