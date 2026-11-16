using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

/// <summary>Manages the questions belonging to one package without changing the active review package.</summary>
public partial class PackageQuestionsWindow : Window
{
    private readonly LocalStore _localStore;
    private readonly PackageRecord _package;
    private readonly string _uiLanguage;
    private PackageCardItem[] _packageCards = [];

    /// <summary>Creates the question manager for the specified package.</summary>
    /// <param name="localStore">The local package and card store.</param>
    /// <param name="package">The package to manage.</param>
    /// <param name="uiLanguage">The interface language.</param>
    public PackageQuestionsWindow(LocalStore localStore, PackageRecord package, string uiLanguage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiLanguage);
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        _package = package ?? throw new ArgumentNullException(nameof(package));
        _uiLanguage = uiLanguage;
        InitializeComponent();
        PackageCardsLevelFilter.ItemsSource = new[] { Text("AllCardLevels") }
            .Concat(Enumerable.Range(0, 5).Select(level => level.ToString()))
            .Append(Text("CardReviewLevel5Plus"))
            .ToArray();
        PackageCardsLevelFilter.SelectedIndex = 0;
        PackageCardsHeading.Text = _package.Name;
        RefreshPackageCards();
    }

    /// <summary>Raised after cards are successfully saved or deleted.</summary>
    public event EventHandler? CardsChanged;

    /// <summary>Raised with the identifier of a successfully deleted card.</summary>
    public event Action<string>? CardDeleted;

    private void PackageCardsList_SelectionChanged(object sender, RoutedEventArgs e)
    {
        UpdateCardActions();
    }

    private void PackageCardsSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshVisiblePackageCards();
    }

    private void PackageCardsLevelFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshVisiblePackageCards();
    }

    private void AddCard_Click(object sender, RoutedEventArgs e)
    {
        if (_packageCards.Length >= DeckV2Parser.MaximumCards)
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
                _package.Id,
                content,
                DateTimeOffset.UtcNow);
            RefreshPackageCards(card.Id);
            CardsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageCards();
        }
        catch (ArgumentOutOfRangeException)
        {
            MessageBox.Show(
                this,
                Text("CardLimitReached"),
                Text("CardEditorInvalidTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            RefreshPackageCards();
        }
    }

    private void EditCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackageCard is not { } selectedCard)
        {
            return;
        }

        if (selectedCard.Card.DeckContent is not null)
        {
            MessageBox.Show(this, Text("DeckEditSource"), Text("EditCard"), MessageBoxButton.OK, MessageBoxImage.Information);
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
            if (!_localStore.UpdateCard(selectedCard.Card.Id, content, editor.EditedReviewLevel))
            {
                MessageBox.Show(
                    this,
                    Text("CardMissing"),
                    Text("CardEditorInvalidTitle"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageCards();
                return;
            }

            RefreshPackageCards(selectedCard.Card.Id);
            CardsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotSaved", exception);
            RefreshPackageCards(selectedCard.Card.Id);
        }
    }

    private void DeleteCard_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedPackageCard is not { } selectedCard)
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
            if (!_localStore.DeleteCard(_package.Id, selectedCard.Card.Id))
            {
                MessageBox.Show(
                    this,
                    Text("CardMissing"),
                    Text("DeleteFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshPackageCards();
                return;
            }

            CardDeleted?.Invoke(selectedCard.Card.Id);
            RefreshPackageCards();
            CardsChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("CardNotDeleted", exception);
        }
    }

    private void UpdateCardActions()
    {
        EditCardButton.IsEnabled = SelectedPackageCard is { Card.DeckContent: null };
        EditCardButton.ToolTip = SelectedPackageCard?.Card.DeckContent is not null ? Text("DeckEditSource") : null;
        DeleteCardButton.IsEnabled = SelectedPackageCard is not null;
    }

    private void RefreshPackageCards(string? preferredCardId = null)
    {
        PackageCardsList.ItemsSource = Array.Empty<PackageCardItem>();
        PackageCardsList.SelectedItem = null;
        _packageCards = [];
        AddCardButton.IsEnabled = false;
        try
        {
            _packageCards = _localStore.GetCards(_package.Id)
                .Select(PackageCardItem.Create)
                .ToArray();
            RefreshVisiblePackageCards(preferredCardId);
            AddCardButton.IsEnabled = _packageCards.Length < DeckV2Parser.MaximumCards;
        }
        catch (LocalStorageException exception)
        {
            PackageCardsStatusText.Text = Text("PackageCardsNotLoaded");
            ShowPackageStorageError("PackageCardsNotLoaded", exception);
        }
        UpdateCardActions();
    }

    private void RefreshVisiblePackageCards(string? preferredCardId = null)
    {
        var selectedCardId = preferredCardId ?? SelectedPackageCard?.Card.Id;
        var query = PackageCardsSearchTextBox.Text.Trim();
        var level = PackageCardsLevelFilter.SelectedIndex - 1;
        var visibleCards = _packageCards
            .Where(card => level < 0
                || (level == 5 ? card.Card.ReviewLevel >= 5 : card.Card.ReviewLevel == level))
            .Where(card => card.SearchText.Contains(
                query,
                StringComparison.CurrentCultureIgnoreCase))
            .ToArray();

        PackageCardsList.ItemsSource = visibleCards;
        PackageCardsList.SelectedItem = visibleCards.FirstOrDefault(
            card => card.Card.Id == selectedCardId);
        PackageCardsStatusText.Text = _packageCards.Length == 0
            ? Text("PackageHasNoCards")
            : visibleCards.Length == 0
                ? Text("NoCardsMatchSearch")
                : string.Empty;
        UpdateCardActions();
    }

    private void ShowPackageStorageError(string operationKey, LocalStorageException exception) =>
        StorageErrorDialog.Show(this, operationKey, exception);

    private string Text(string key) => UiText.Get(key, _uiLanguage);

    private PackageCardItem? SelectedPackageCard =>
        PackageCardsList.SelectedItem as PackageCardItem;

    private sealed record PackageCardItem(CardRecord Card)
    {
        public static PackageCardItem Create(CardRecord card)
        {
            if (card.ImageData is null)
            {
                return new PackageCardItem(card);
            }

            try
            {
                return new PackageCardItem(card)
                {
                    QuestionImage = CardImageSource.Load(card.ImageData)
                };
            }
            catch (InvalidDataException)
            {
                return new PackageCardItem(card)
                {
                    QuestionImageError = UiText.Get(
                        "QuestionImageCouldNotBeLoaded",
                        UiResources.CurrentLanguage)
                };
            }
        }

        public string Question => Card.Question;
        public string ReviewLevelDisplay => Card.ReviewLevel.ToString();
        public BitmapImage? QuestionImage { get; private init; }
        public string? QuestionImageError { get; private init; }
        public string Answer => Card.Answer;
        public string? Explanation => Card.Explanation;
        public string? Language => Card.Language;
        public string TagsDisplay => string.Join(", ", Card.Tags);
        public bool IsQcm => Card.Type == CardType.Qcm;
        public string ChoicesDisplay => CardChoices.FormatDisplay(Card.Choices);
        public string SearchText =>
            $"{Question} {Answer} {Explanation} {Language} {TagsDisplay} {ChoicesDisplay}";
    }
}
