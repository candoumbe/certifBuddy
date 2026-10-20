using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow : Window
{
    private readonly AssistantSession _assistantSession;
    private readonly LocalStore _localStore;
    private readonly CompanionCharacterStateMachine _characterStateMachine = new();
    private readonly PackageImportFileReader _packageImportFileReader = new();
    private bool _isRefreshingPackages;
    private bool _isRefreshingPreferences;
    private string? _lastReviewCardId;

    public MainWindow(AssistantSession assistantSession, LocalStore localStore)
    {
        _assistantSession = assistantSession ?? throw new ArgumentNullException(nameof(assistantSession));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        InitializeComponent();
        _characterStateMachine.StateChanged += state => CompanionCharacter.State = state;
        RefreshAssistantControls();
        RefreshAssistantPreferences();
        RefreshPackageList();
    }

    private void StartAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: true);
        if (_assistantSession.IsActive)
        {
            PresentNextReviewCard();
        }
    }

    private void PauseAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: false);
    }

    private void PresentReview_Click(object sender, RoutedEventArgs e)
    {
        PresentNextReviewCard();
    }

    private void SaveInterval_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(
                IntervalMinutesTextBox.Text,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var intervalMinutes)
            || intervalMinutes is < 1 or > 120)
        {
            MessageBox.Show(
                "Saisissez un nombre entier de minutes compris entre 1 et 120.",
                "Intervalle invalide",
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
                IntervalSeconds = intervalMinutes * 60
            });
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
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshAssistantPreferences();
        }
    }

    private void Quit_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void ImportPackage_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new OpenFileDialog
        {
            Title = "Sélectionner un paquet JSON Certif Buddy",
            Filter = "Paquet JSON Certif Buddy (*.json)|*.json",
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
            package = _packageImportFileReader.Read(fileDialog.FileName);
        }
        catch (PackageImportException exception)
        {
            MessageBox.Show(
                exception.Message,
                "Import impossible",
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
            RefreshPackageList();
            MessageBox.Show(
                $"Le paquet « {records.Package.Name} » et ses {records.Cards.Count} cartes ont été importés.",
                "Import terminé",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (LocalStorageException exception)
        {
            MessageBox.Show(
                $"Le paquet n’a pas été enregistré : {exception.Message}",
                "Erreur de stockage",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void PackagesList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPackages)
        {
            return;
        }

        if (SelectedPackage is not { } selectedPackage)
        {
            RefreshPackageList();
            return;
        }

        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with
            {
                ActivePackageId = selectedPackage.Package.Id
            });
            PackageNameTextBox.Text = selectedPackage.Package.Name;
            UpdatePackageActions();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("La sélection du paquet n’a pas été enregistrée", exception);
            RefreshPackageList();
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
                    "Ce paquet n’existe plus dans le stockage local.",
                    "Renommage impossible",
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
                exception.Message,
                "Nom de paquet invalide",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("Le paquet n’a pas été renommé", exception);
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
            $"Supprimer le paquet « {selectedPackage.Package.Name} » et toutes ses cartes, étiquettes et données de révision ? Cette action est définitive.",
            "Confirmer la suppression",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            if (!_localStore.DeletePackage(selectedPackage.Package.Id))
            {
                MessageBox.Show(
                    "Ce paquet n’existe plus dans le stockage local.",
                    "Suppression impossible",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList();
                return;
            }

            if (activePackageId == selectedPackage.Package.Id)
            {
                _assistantSession.Pause();
                RefreshAssistantControls();
            }

            RefreshPackageList();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("Le paquet n’a pas été supprimé", exception);
        }
    }

    private void DownloadImportTemplate_Click(object sender, RoutedEventArgs e)
    {
        var fileDialog = new SaveFileDialog
        {
            Title = "Enregistrer un modèle de paquet JSON",
            Filter = "Paquet JSON Certif Buddy (*.json)|*.json",
            DefaultExt = ".json",
            FileName = "certif-buddy-package-v1.json",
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
                $"Le modèle JSON a été enregistré dans :{Environment.NewLine}{fileDialog.FileName}{Environment.NewLine}{Environment.NewLine}Remplacez les exemples en conservant les noms de champs et la structure.",
                "Modèle enregistré",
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

    private static void ShowTemplateSaveError(Exception exception)
    {
        MessageBox.Show(
            $"Le modèle n’a pas pu être enregistré : {exception.Message}",
            "Erreur d’enregistrement",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void UpdateAssistantState(bool isActive)
    {
        try
        {
            var settings = _localStore.GetSettings();
            if (isActive
                && (settings.ActivePackageId is not { } activePackageId
                    || !_localStore.GetPackageSummaries().Any(
                        summary => summary.Package.Id == activePackageId
                            && summary.CardCount > 0)))
            {
                MessageBox.Show(
                    "Aucun paquet non vide n’est sélectionné. Sélectionnez ou importez un paquet contenant au moins une carte, puis réessayez.",
                    "Activation impossible",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _localStore.SaveSettings(settings with { AssistantEnabled = isActive });
            if (isActive)
            {
                _assistantSession.Start();
            }
            else
            {
                _assistantSession.Pause();
            }

            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            MessageBox.Show(
                $"Le réglage de l’assistant n’a pas été enregistré : {exception.Message}",
                "Certif Buddy",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void PresentNextReviewCard()
    {
        if (!_assistantSession.IsActive)
        {
            return;
        }

        try
        {
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            if (activePackageId is null)
            {
                MessageBox.Show(
                    "Sélectionnez un paquet contenant des cartes avant de lancer une révision.",
                    "Aucune carte disponible",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var cardId = _localStore.GetNextReviewCardId(
                activePackageId,
                DateTimeOffset.UtcNow,
                _lastReviewCardId);
            if (cardId is null)
            {
                MessageBox.Show(
                    "Aucune carte n’est actuellement à réviser.",
                    "Révision terminée",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var card = _localStore.GetCards(activePackageId).FirstOrDefault(
                candidate => candidate.Id == cardId);
            if (card is null)
            {
                throw new LocalStorageException(
                    "La carte sélectionnée n’existe plus dans le paquet actif.",
                    new InvalidOperationException($"Carte introuvable : {cardId}."));
            }

            var promptWindow = new ReviewPromptWindow(card, _localStore)
            {
                Owner = this
            };
            promptWindow.ShowDialog();
            if (promptWindow.HasReviewEvent)
            {
                _lastReviewCardId = card.Id;
            }
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("La sollicitation n’a pas pu être enregistrée", exception);
        }
    }

    private void RefreshAssistantPreferences()
    {
        try
        {
            _isRefreshingPreferences = true;
            var settings = _localStore.GetSettings();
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

    private static void ShowSettingsStorageError(LocalStorageException exception)
    {
        MessageBox.Show(
            $"Les préférences n’ont pas pu être enregistrées ou chargées : {exception.Message}",
            "Erreur de stockage",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private void RefreshAssistantControls()
    {
        CompanionCharacter.IsPaused = !_assistantSession.IsActive;
        AssistantStatus.Text = _assistantSession.IsActive
            ? "L’assistant est démarré pour cette session."
            : "L’assistant est en pause.";
        StartButton.IsEnabled = !_assistantSession.IsActive;
        PauseButton.IsEnabled = _assistantSession.IsActive;
        PresentReviewButton.IsEnabled = _assistantSession.IsActive;
    }

    private void RefreshPackageList()
    {
        try
        {
            _isRefreshingPackages = true;
            var summaries = _localStore.GetPackageSummaries();
            var activePackageId = _localStore.GetSettings().ActivePackageId;
            PackagesList.ItemsSource = summaries;
            PackagesList.SelectedItem = summaries.FirstOrDefault(
                summary => summary.Package.Id == activePackageId);
            PackageNameTextBox.Text = SelectedPackage?.Package.Name ?? string.Empty;
            UpdatePackageActions();
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("La liste des paquets n’a pas pu être chargée", exception);
            PackagesList.ItemsSource = Array.Empty<PackageSummary>();
            PackagesList.SelectedItem = null;
            PackageNameTextBox.Clear();
            UpdatePackageActions();
        }
        finally
        {
            _isRefreshingPackages = false;
        }
    }

    private void UpdatePackageActions()
    {
        var hasSelection = SelectedPackage is not null;
        RenamePackageButton.IsEnabled = hasSelection;
        DeletePackageButton.IsEnabled = hasSelection;
    }

    private static void ShowPackageStorageError(string operation, LocalStorageException exception)
    {
        MessageBox.Show(
            $"{operation} : {exception.Message}",
            "Erreur de stockage",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }

    private PackageSummary? SelectedPackage => PackagesList.SelectedItem as PackageSummary;
}