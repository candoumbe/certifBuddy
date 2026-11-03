using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class CardEditorWindow : Window
{
    private readonly string _uiLanguage;
    private byte[]? _imageData;
    private byte[]? _answerImageData;

    public CardEditorWindow(CardRecord? card, string uiLanguage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uiLanguage);
        _uiLanguage = uiLanguage;
        InitializeComponent();
        ReviewLevelPanel.Visibility = card is null ? Visibility.Collapsed : Visibility.Visible;
        var reviewLevels = Enumerable.Range(0, 6)
            .Select(level => level.ToString(CultureInfo.InvariantCulture))
            .ToList();
        if (card is { ReviewLevel: > 5 })
        {
            reviewLevels.Add(card.ReviewLevel.ToString(CultureInfo.InvariantCulture));
        }

        ReviewLevelComboBox.ItemsSource = reviewLevels;
        ReviewLevelComboBox.Text = (card?.ReviewLevel ?? 0).ToString(CultureInfo.InvariantCulture);
        EditorHeading.Text = Text(card is null ? "CreateCardTitle" : "EditCardTitle");
        QuestionTextBox.Text = card?.Question ?? string.Empty;
        _imageData = card?.ImageData?.ToArray();
        _answerImageData = card?.AnswerImageData?.ToArray();
        SetImagePreview(QuestionImagePreview, RemoveImageButton, _imageData);
        SetImagePreview(AnswerImagePreview, RemoveAnswerImageButton, _answerImageData);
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

    /// <summary>Gets the non-negative review level entered in the editor.</summary>
    public int EditedReviewLevel =>
        int.Parse(ReviewLevelComboBox.Text, NumberStyles.None, CultureInfo.InvariantCulture);

    private void SaveCard_Click(object sender, RoutedEventArgs e)
    {
        if (ReviewLevelPanel.Visibility == Visibility.Visible)
        {
            if (!int.TryParse(
                ReviewLevelComboBox.Text,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out _))
            {
                ValidationMessage.Text = Text("CardEditorLevelInvalid");
                ValidationMessage.Visibility = Visibility.Visible;
                return;
            }
        }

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
                ImageData = _imageData,
                AnswerImageData = _answerImageData
            });
            DialogResult = true;
        }
        catch (ArgumentException exception)
        {
            ValidationMessage.Text = Text(exception.ParamName switch
            {
                "question" => "QuestionRequired",
                "answer" => "AnswerRequired",
                "answerImage" => "CardImageInvalid",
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
        ChooseImageFile(
            imageData => _imageData = imageData,
            SetQuestionImagePreview);
    }

    private void ChooseAnswerImage_Click(object sender, RoutedEventArgs e)
    {
        ChooseImageFile(
            imageData => _answerImageData = imageData,
            SetAnswerImagePreview);
    }

    private void ChooseImageFile(
        Action<byte[]> setImageData,
        Action<byte[]?> setPreview)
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
            setImageData(imageData);
            setPreview(imageData);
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
        SetQuestionImagePreview(null);
        ValidationMessage.Visibility = Visibility.Collapsed;
    }

    private void RemoveAnswerImage_Click(object sender, RoutedEventArgs e)
    {
        _answerImageData = null;
        SetAnswerImagePreview(null);
        ValidationMessage.Visibility = Visibility.Collapsed;
    }

    private void SetQuestionImagePreview(byte[]? imageData) =>
        SetImagePreview(QuestionImagePreview, RemoveImageButton, imageData);

    private void SetAnswerImagePreview(byte[]? imageData) =>
        SetImagePreview(AnswerImagePreview, RemoveAnswerImageButton, imageData);

    private void SetImagePreview(Image preview, Button removeButton, byte[]? imageData)
    {
        if (imageData is null)
        {
            preview.Source = null;
            preview.Visibility = Visibility.Collapsed;
            removeButton.IsEnabled = false;
            return;
        }

        try
        {
            preview.Source = CardImageSource.Load(imageData);
            preview.Visibility = Visibility.Visible;
            removeButton.IsEnabled = true;
        }
        catch (InvalidDataException)
        {
            preview.Source = null;
            preview.Visibility = Visibility.Collapsed;
            removeButton.IsEnabled = true;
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
