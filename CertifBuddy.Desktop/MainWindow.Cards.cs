using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private void PackageCardsList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdatePackageCardActions();
        UpdateCardActions();
    }

    private void AddCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || selectedPackage.CardCount >= PackageImportParser.MaximumCards)
        {
            return;
        }

        var editor = new CardEditorWindow(card: null, _uiLanguage)
        {
            Owner = this
        };
        if (editor.ShowDialog() != true || editor.EditedContent is not { } content)
        {
            return;
        }

        try
        {
            var card = _localStore.CreateCard(
                selectedPackage.Package.Id,
                content,
                DateTimeOffset.UtcNow);
            RefreshPackageList(selectedPackage.Package.Id, card.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id);
        }
        catch (ArgumentOutOfRangeException)
        {
            MessageBox.Show(
                this,
                Text("CardLimitReached"),
                Text("CardEditorInvalidTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshPackageList(selectedPackage.Package.Id);
        }
    }

    private void EditCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || PackageCardsList.SelectedItem is not PackageCardItem selectedCard)
        {
            return;
        }

        var editor = new CardEditorWindow(selectedCard.Card, _uiLanguage)
        {
            Owner = this
        };
        if (editor.ShowDialog() != true || editor.EditedContent is not { } content)
        {
            return;
        }

        try
        {
            if (!_localStore.UpdateCard(selectedCard.Card.Id, content))
            {
                MessageBox.Show(
                    this,
                    Text("CardMissing"),
                    Text("CardEditorInvalidTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList(selectedPackage.Package.Id);
                return;
            }

            RefreshPackageList(selectedPackage.Package.Id, selectedCard.Card.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageList(selectedPackage.Package.Id, selectedCard.Card.Id);
        }
    }

    private void DeleteCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackage is not { } selectedPackage
            || SelectedPackageCard is not { } selectedCard)
        {
            return;
        }

        var confirmation = MessageBox.Show(
            this,
            UiText.Format(
                "ConfirmDeleteCardMessage",
                _uiLanguage,
                selectedCard.Question),
            Text("ConfirmDeleteTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            if (!_localStore.DeleteCard(selectedPackage.Package.Id, selectedCard.Card.Id))
            {
                MessageBox.Show(
                    Text("CardMissing"),
                    Text("DeleteFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageList(selectedPackage.Package.Id);
                return;
            }

            if (_activePromptWindow?.CardId == selectedCard.Card.Id)
            {
                _activePromptWindow.CloseAfterCardDeletion();
            }

            RefreshPackageList(selectedPackage.Package.Id);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotDeleted", exception);
        }
    }

    private void UpdateCardActions() =>
        DeleteCardButton.IsEnabled = SelectedPackage is not null
            && SelectedPackageCard is not null;

    private void UpdatePackageCardActions() =>
        EditCardButton.IsEnabled = SelectedPackage is not null
            && PackageCardsList.SelectedItem is PackageCardItem;

    private void RefreshPackageCards(
        PackageSummary? selectedPackage,
        string? preferredCardId = null)
    {
        PackageCardsHeading.Text = selectedPackage?.Package.Name ?? Text("PackageCardsHeading");
        PackageCardsList.ItemsSource = Array.Empty<PackageCardItem>();
        PackageCardsList.SelectedItem = null;
        if (selectedPackage is null)
        {
            PackageCardsStatusText.Text = PackagesList.Items.Count == 0
                ? Text("NoPackagesAvailable")
                : Text("SelectPackageToViewCards");
            UpdatePackageCardActions();
            UpdateCardActions();
            return;
        }

        try
        {
            var cards = _localStore.GetCards(selectedPackage.Package.Id)
                .Select(card => new PackageCardItem(card))
                .ToArray();
            PackageCardsList.ItemsSource = cards;
            PackageCardsList.SelectedItem = cards.FirstOrDefault(
                card => card.Card.Id == preferredCardId);
            PackageCardsStatusText.Text = cards.Length == 0
                ? Text("PackageHasNoCards")
                : string.Empty;
        }
        catch (LocalStorageException exception)
        {
            PackageCardsStatusText.Text = Text("PackageCardsNotLoaded");
            ShowPackageStorageError("PackageCardsNotLoaded", exception);
        }
        UpdatePackageCardActions();
        UpdateCardActions();
    }

    private PackageCardItem? SelectedPackageCard =>
        PackageCardsList.SelectedItem as PackageCardItem;

    private sealed record PackageCardItem(CardRecord Card)
    {
        public string Question => Card.Question;
        public string Answer => Card.Answer;
        public string? Explanation => Card.Explanation;
        public string? Language => Card.Language;
        public string TagsDisplay => string.Join(", ", Card.Tags);
    }
}
