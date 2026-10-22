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
        AnswerTextBox.Text = card?.Answer ?? string.Empty;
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
            EditedContent = CardContentValidator.ValidateAndNormalize(new CardContent(
                QuestionTextBox.Text,
                AnswerTextBox.Text,
                ExplanationTextBox.Text,
                LanguageTextBox.Text,
                tags));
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
                _ => "CardEditorInvalid"
            });
            ValidationMessage.Visibility = Visibility.Visible;
        }
    }

    private string Text(string key) => UiText.Get(key, _uiLanguage);
}
