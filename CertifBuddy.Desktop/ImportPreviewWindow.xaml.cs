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
        _review = new PackageImportReview(package, UiResources.CurrentLanguage);
        InitializeComponent();
        PackageNameTextBox.Text = package.Title;
        var countKey = package.Cards.Count == 1
            ? "CardCountInSourceSingular"
            : "CardCountInSourcePlural";
        CardCountText.Text = UiText.Format(
            countKey,
            UiResources.CurrentLanguage,
            package.Cards.Count);
        DataContext = _review;
        CardsList.ItemsSource = _review.Cards;
    }

    public PackageImportRecords ImportRecords =>
        _importRecords
        ?? throw new InvalidOperationException(
            UiText.Get("NoImportConfirmed", UiResources.CurrentLanguage));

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
            PackageNameError.Text = exception.Message.Contains(
                "entre 1 et 100 caractères",
                StringComparison.Ordinal)
                ? UiText.Get("PackageNameValidation", UiResources.CurrentLanguage)
                : exception.Message;
            PackageNameTextBox.Focus();
        }
    }
}
