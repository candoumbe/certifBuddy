using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

/// <summary>Read-only preview of the cards of a library package before it is downloaded.</summary>
public partial class LibraryCardsWindow : Window
{
    public LibraryCardsWindow(LibraryPackage libraryPackage)
    {
        ArgumentNullException.ThrowIfNull(libraryPackage);
        InitializeComponent();
        var language = UiResources.CurrentLanguage;
        Title = $"{UiText.Get("LibraryCardsTitle", language)} — {libraryPackage.Title}";
        PackageTitleText.Text = libraryPackage.Title;
        CardCountText.Text = UiText.Format(
            libraryPackage.CardCount == 1 ? "PackageCardCount" : "PackageCardCountPlural",
            language,
            libraryPackage.CardCount);
        CardsList.ItemsSource = libraryPackage.Package.Cards
            .Select((card, index) => new LibraryCardItem(
                UiText.Format("CardLabel", language, index + 1),
                card))
            .ToArray();
    }

    private sealed record LibraryCardItem(string DisplayLabel, ImportedCard Card)
    {
        public bool HasImage => Card.ImageData is not null;

        public bool HasAnswerImage => Card.AnswerImageData is not null;

        public bool HasAnswer => !string.IsNullOrWhiteSpace(Card.Answer);
    }
}
