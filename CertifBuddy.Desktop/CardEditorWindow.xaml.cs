using System.IO;
using System.Windows;
using Microsoft.Win32;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class CardEditorWindow : Window
{
    private readonly string _uiLanguage;
    private byte[]? _imageData;

    public CardEditorWindow(CardRecord? card, string uiLanguage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiLanguage);
        _uiLanguage = uiLanguage;
        InitializeComponent();
        EditorHeading.Text = Text(card is null ? "CreateCardTitle" : "EditCardTitle");
        QuestionTextBox.Text = card?.Question ?? string.Empty;
        _imageData = card?.ImageData?.ToArray();
        SetImagePreview(_imageData);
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
                    : Array.Empty<CardChoice>(),
                ImageData = _imageData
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
                "image" => "CardImageInvalid",
                _ => "CardEditorInvalid"
            });
            ValidationMessage.Visibility = Visibility.Visible;
        }
    }

    private void ChooseImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            CheckFileExists = true,
            Filter = "Images PNG/JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
            Title = Text("CardImageChoose")
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            using var stream = File.OpenRead(dialog.FileName);
            if (stream.Length is < 1 or > CardImageValidator.MaximumImageSizeBytes)
            {
                ShowImageError();
                return;
            }

            var imageData = new byte[(int)stream.Length];
            stream.ReadExactly(imageData);
            if (CardImageValidator.GetValidationError(imageData) is not null)
            {
                ShowImageError();
                return;
            }

            _ = CardImageSource.Load(imageData);
            _imageData = imageData;
            SetImagePreview(_imageData);
            ValidationMessage.Visibility = Visibility.Collapsed;
        }
        catch (Exception exception) when (
            exception is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or InvalidOperationException)
        {
            ShowImageError();
        }
    }

    private void RemoveImage_Click(object sender, RoutedEventArgs e)
    {
        _imageData = null;
        SetImagePreview(null);
        ValidationMessage.Visibility = Visibility.Collapsed;
    }

    private void SetImagePreview(byte[]? imageData)
    {
        if (imageData is null)
        {
            QuestionImagePreview.Source = null;
            QuestionImagePreview.Visibility = Visibility.Collapsed;
            RemoveImageButton.IsEnabled = false;
            return;
        }

        try
        {
            QuestionImagePreview.Source = CardImageSource.Load(imageData);
            QuestionImagePreview.Visibility = Visibility.Visible;
            RemoveImageButton.IsEnabled = true;
        }
        catch (InvalidDataException)
        {
            QuestionImagePreview.Source = null;
            QuestionImagePreview.Visibility = Visibility.Collapsed;
            RemoveImageButton.IsEnabled = true;
            ShowImageError();
        }
    }

    private void ShowImageError()
    {
        ValidationMessage.Text = Text("CardImageInvalid");
        ValidationMessage.Visibility = Visibility.Visible;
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
