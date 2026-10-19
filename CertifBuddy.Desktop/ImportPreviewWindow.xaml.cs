using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ImportPreviewWindow : Window
{
    private readonly ImportedPackage _package;
    private PackageImportRecords? _importRecords;

    public ImportPreviewWindow(ImportedPackage package)
    {
        _package = package ?? throw new ArgumentNullException(nameof(package));
        InitializeComponent();
        PackageNameTextBox.Text = package.Title;
        var cardLabel = package.Cards.Count == 1 ? "carte" : "cartes";
        CardCountText.Text = $"{package.Cards.Count} {cardLabel} seront créées dans l’ordre du fichier.";
        CardsList.ItemsSource = package.Cards;
    }

    public PackageImportRecords ImportRecords =>
        _importRecords
        ?? throw new InvalidOperationException("Aucun import n’a été confirmé.");

    private void CreatePackage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _importRecords = _package.CreateRecords(
                PackageNameTextBox.Text,
                DateTimeOffset.UtcNow);
            DialogResult = true;
        }
        catch (ArgumentException exception)
        {
            PackageNameError.Text = exception.Message;
            PackageNameTextBox.Focus();
        }
    }
}
