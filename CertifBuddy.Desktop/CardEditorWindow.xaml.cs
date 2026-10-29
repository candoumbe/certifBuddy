using System.Windows;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class CardEditorWindow : Window
{
    private readonly string _uiLanguage;

    public CardEditorWindow(CardRecord? card, string uiLanguage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiLanguage);
        _uiLanguage = uiLanguage;
        InitializeComponent();
        EditorHeading.Text = Text(card is null ? "CreateCardTitle" : "EditCardTitle");
        QuestionTextBox.Text = card?.Question ?? string.Empty;
        var isQcm = card?.Type == CardType.Qcm;
        CardTypeComboBox.SelectedIndex = isQcm ? 1 : 0;
        ChoicesTextBox.Text = isQcm ? CardChoices.FormatEditorText(card!.Choices) : string.Empty;
        // A derived QCM answer is left empty so it follows later edits of the choices.
        AnswerTextBox.Text = card is null
            || (isQcm && !CardChoices.HasCustomAnswer(card.Type, card.Answer, card.Choices))
            ? string.Empty
            : card.Answer;
        ExplanationTextBox.Text = card?.Explanation ?? string.Empty;
        LanguageTextBox.Text = card?.Language ?? string.Empty;
        TagsTextBox.Text = card is null
            ? string.Empty
            : string.Join(Environment.NewLine, card.Tags);
    }

    public CardContent? EditedContent { get; private set; }

    private void SaveCard_Click(object sender, RoutedEventArgs e)
    {
        var tags = TagsTextBox.Text.Split(
            ['\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            var type = SelectedCardType;
            EditedContent = CardContentValidator.ValidateAndNormalize(new CardContent(
                QuestionTextBox.Text,
                AnswerTextBox.Text,
                ExplanationTextBox.Text,
                LanguageTextBox.Text,
                tags)
            {
                Type = type,
                Choices = type == CardType.Qcm
                    ? CardChoices.ParseEditorText(ChoicesTextBox.Text)
                    : Array.Empty<CardChoice>()
            });
            DialogResult = true;
        }
        catch (ArgumentException exception)
        {
            ValidationMessage.Text = Text(exception.ParamName switch
            {
                "question" => "QuestionRequired",
                "answer" => "AnswerRequired",
                "language" => "CardEditorLanguageInvalid",
                "tags" => "CardEditorTagsInvalid",
                "choices" => "CardEditorChoicesInvalid",
                _ => "CardEditorInvalid"
            });
            ValidationMessage.Visibility = Visibility.Visible;
        }
    }

    private CardType SelectedCardType =>
        CardTypeComboBox.SelectedIndex == 1 ? CardType.Qcm : CardType.Card;

    private void CardTypeComboBox_SelectionChanged(
        object sender,
        System.Windows.Controls.SelectionChangedEventArgs e)
    {
        var visibility = SelectedCardType == CardType.Qcm ? Visibility.Visible : Visibility.Collapsed;
        ChoicesPanel.Visibility = visibility;
        QcmAnswerHintTextBlock.Visibility = visibility;
    }

    private string Text(string key) => UiText.Get(key, _uiLanguage);
}
