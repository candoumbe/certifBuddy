using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class ImportPreviewWindow : Window
{
    private readonly PackageImportReview _review;
    private PackageImportRecords? _importRecords;

    public ImportPreviewWindow(ImportedPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        _review = new PackageImportReview(package);
        InitializeComponent();
        PackageNameTextBox.Text = package.Title;
        var cardLabel = package.Cards.Count == 1 ? "carte" : "cartes";
        CardCountText.Text = $"{package.Cards.Count} {cardLabel} dans le fichier source.";
        DataContext = _review;
        CardsList.ItemsSource = _review.Cards;
    }

    public PackageImportRecords ImportRecords =>
        _importRecords
        ?? throw new InvalidOperationException("Aucun import n’a été confirmé.");

    private void CreatePackage_Click(object sender, RoutedEventArgs e)
    {
        if (!_review.CanConfirm)
        {
            return;
        }

        try
        {
            _importRecords = _review.CreateRecords(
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
