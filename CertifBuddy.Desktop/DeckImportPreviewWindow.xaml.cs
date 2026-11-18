using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class DeckImportPreviewWindow : Window
{
    public DeckImportPreviewWindow(string title, DeckImportChangeSummary changes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(changes);
        InitializeComponent();
        DeckTitleText.Text = title;
        ChangeSummaryText.Text = UiText.Format(
            "DeckImportCountSummary",
            UiResources.CurrentLanguage,
            changes.Added,
            changes.Modified,
            changes.Removed);
    }

    private void ApplyChanges_Click(object sender, RoutedEventArgs e) =>
        DialogResult = true;
}
