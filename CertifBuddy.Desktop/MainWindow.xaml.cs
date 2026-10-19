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

    public MainWindow(AssistantSession assistantSession, LocalStore localStore)
    {
        _assistantSession = assistantSession ?? throw new ArgumentNullException(nameof(assistantSession));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        InitializeComponent();
        _characterStateMachine.StateChanged += state => CompanionCharacter.State = state;
        RefreshAssistantControls();
    }

    private void StartAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: true);
    }

    private void PauseAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: false);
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

    private void RefreshAssistantControls()
    {
        CompanionCharacter.IsPaused = !_assistantSession.IsActive;
        AssistantStatus.Text = _assistantSession.IsActive
            ? "L’assistant est démarré pour cette session."
            : "L’assistant est en pause.";
        StartButton.IsEnabled = !_assistantSession.IsActive;
        PauseButton.IsEnabled = _assistantSession.IsActive;
    }
}