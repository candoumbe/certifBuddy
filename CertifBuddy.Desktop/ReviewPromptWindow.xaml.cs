using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class ReviewPromptWindow : Window
{
    private const double BubbleGap = 2;

    private CardRecord _card;
    private readonly LocalStore _localStore;
    private readonly List<QcmChoiceView> _qcmChoices = [];
    private ReviewEvent? _reviewEvent;
    private bool _isAnswerRevealed;
    private bool _isFinalizing;
    private bool _isFinalized;
    private ScreenRect? _companionBounds;
    private ScreenRect? _workArea;
    private int _sizePercent = 100;
    private bool _isPreview;
    private double? _pendingQuestionScrollOffset;

    public ReviewPromptWindow(CardRecord card, LocalStore localStore, string? packageName = null)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        InitializeComponent();
        RefreshCardContent();
        if (!string.IsNullOrWhiteSpace(packageName))
        {
            PackageOriginTextBlock.Text = UiText.Format(
                "ReviewPackageOrigin",
                UiResources.CurrentLanguage,
                packageName);
            PackageOriginTextBlock.Visibility = Visibility.Visible;
        }
    }

    /// <summary>
    /// Creates a sample bubble used to judge the bubble size: it looks like a real question
    /// but never reads or writes review data, and its answer buttons simply close it.
    /// </summary>
    internal static ReviewPromptWindow CreatePreview(LocalStore localStore)
    {
        var language = UiResources.CurrentLanguage;
        var card = new CardRecord(
            "bubble-preview",
            "bubble-preview",
            0,
            UiText.Get("BubblePreviewQuestion", language),
            UiText.Get("BubblePreviewAnswer", language),
            UiText.Get("BubblePreviewExplanation", language),
            language,
            DateTimeOffset.UtcNow,
            []);
        var preview = new ReviewPromptWindow(card, localStore) { _isPreview = true };
        preview.BubbleTitleTextBlock.SetResourceReference(TextBlock.TextProperty, "BubblePreviewTitle");
        return preview;
    }

    /// <summary>Gets whether this bubble is a size preview that records nothing.</summary>
    public bool IsPreview => _isPreview;

    public event EventHandler? AnotherQuestionRequested;

    internal bool ReplaceCard(CardRecord card, string? packageName)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!TryFinalize(ReviewOutcome.Passed))
        {
            return false;
        }

        _card = card;
        _reviewEvent = null;
        _isAnswerRevealed = false;
        _isFinalized = false;
        RecordedOutcome = null;
        IsEnabled = true;
        _qcmChoices.Clear();
        RefreshCardContent();
        PackageOriginTextBlock.Text = string.IsNullOrWhiteSpace(packageName)
            ? string.Empty
            : UiText.Format("ReviewPackageOrigin", UiResources.CurrentLanguage, packageName);
        PackageOriginTextBlock.Visibility = string.IsNullOrWhiteSpace(packageName)
            ? Visibility.Collapsed
            : Visibility.Visible;
        RevealAnswerButton.Visibility = Visibility.Visible;
        ReviewActionsPanel.Visibility = Visibility.Collapsed;
        EditCardButton.Visibility = Visibility.Collapsed;
        QuestionScrollViewer.ScrollToTop();
        StartReview();
        return !HasStorageFailure;
    }

    private void RefreshCardContent()
    {
        var selectedChoices = _qcmChoices
            .Where(view => view.Selector.IsChecked == true)
            .Select(view => view.Choice.Text)
            .ToHashSet(StringComparer.Ordinal);
        _qcmChoices.Clear();
        QcmChoicesPanel.Children.Clear();

        QuestionTextBlock.Text = _card.Question;
        QuestionTextBlock.Visibility = string.IsNullOrWhiteSpace(_card.Question)
            ? Visibility.Collapsed
            : Visibility.Visible;
        QuestionImage.Source = null;
        QuestionImage.Visibility = Visibility.Collapsed;
        QuestionImageEnlargeButton.Visibility = Visibility.Collapsed;
        QuestionImageContainer.Visibility = Visibility.Collapsed;
        QuestionImageErrorTextBlock.Visibility = Visibility.Collapsed;
        if (_card.ImageData is not null)
        {
            try
            {
                QuestionImage.Source = CardImageSource.Load(_card.ImageData);
                QuestionImage.Visibility = Visibility.Visible;
                QuestionImageEnlargeButton.Visibility = Visibility.Visible;
                QuestionImageContainer.Visibility = Visibility.Visible;
            }
            catch (InvalidDataException)
            {
                QuestionImageErrorTextBlock.Visibility = Visibility.Visible;
            }
        }

        AnswerTextBlock.Text = _card.Answer;
        AnswerTextBlock.Visibility = Visibility.Visible;
        AnswerCaptionTextBlock.Visibility = Visibility.Visible;
        AnswerImage.Source = null;
        AnswerImage.Visibility = Visibility.Collapsed;
        AnswerImageEnlargeButton.Visibility = Visibility.Collapsed;
        AnswerImageContainer.Visibility = Visibility.Collapsed;
        AnswerImageErrorTextBlock.Visibility = Visibility.Collapsed;
        if (_card.AnswerImageData is not null)
        {
            try
            {
                AnswerImage.Source = CardImageSource.Load(_card.AnswerImageData);
                AnswerImage.Visibility = Visibility.Visible;
                AnswerImageEnlargeButton.Visibility = Visibility.Visible;
                AnswerImageContainer.Visibility = Visibility.Visible;
            }
            catch (InvalidDataException)
            {
                AnswerImageErrorTextBlock.Visibility = Visibility.Visible;
            }
        }

        if (!string.IsNullOrWhiteSpace(_card.Explanation))
        {
            ExplanationTextBlock.LinkifiedText = _card.Explanation;
            ExplanationTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            ExplanationTextBlock.LinkifiedText = string.Empty;
            ExplanationTextBlock.Visibility = Visibility.Collapsed;
        }

        ExplanationTextBlock.Margin = new Thickness(0, 8, 0, 0);
        QcmPanel.Visibility = Visibility.Collapsed;
        QcmSelfAssessmentTextBlock.Visibility = Visibility.Collapsed;
        if (_card.Type == CardType.Qcm)
        {
            BuildQcmChoices(selectedChoices);
        }

        AnswerPanel.Visibility = _isAnswerRevealed ? Visibility.Visible : Visibility.Collapsed;
        if (_isAnswerRevealed && _card.Type == CardType.Qcm)
        {
            RevealQcmChoices();
        }
    }

    private sealed record QcmChoiceView(
        CardChoice Choice,
        Border Surface,
        System.Windows.Controls.Primitives.ToggleButton Selector,
        TextBlock StatusText);

    private void BuildQcmChoices(IReadOnlySet<string>? selectedChoices = null)
    {
        var language = UiResources.CurrentLanguage;
        var isMultiple = CardChoices.HasMultipleCorrectAnswers(_card.Choices);
        QcmModeTextBlock.Text = UiText.Get(
            isMultiple ? "QcmMultipleAnswersHint" : "QcmSingleAnswerHint",
            language);
        var groupName = $"QcmChoices_{_card.Id}";
        foreach (var choice in _card.Choices)
        {
            var label = new TextBlock
            {
                Text = choice.Text,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 14
            };
            System.Windows.Controls.Primitives.ToggleButton selector = isMultiple
                ? new CheckBox { Content = label }
                : new RadioButton { Content = label, GroupName = groupName };
            selector.VerticalContentAlignment = VerticalAlignment.Center;
            selector.IsChecked = selectedChoices?.Contains(choice.Text) == true;
            AutomationProperties.SetName(selector, choice.Text);

            var status = new TextBlock
            {
                Margin = new Thickness(30, 4, 0, 0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            var content = new StackPanel();
            content.Children.Add(selector);
            content.Children.Add(status);
            var surface = new Border
            {
                Style = (Style)FindResource("QcmChoiceSurfaceStyle"),
                Child = content
            };
            QcmChoicesPanel.Children.Add(surface);
            _qcmChoices.Add(new QcmChoiceView(choice, surface, selector, status));
        }

        QcmPanel.Visibility = Visibility.Visible;
        var hasCustomAnswer = CardChoices.HasCustomAnswer(_card.Type, _card.Answer, _card.Choices);
        var hasAnswerImage = _card.AnswerImageData is not null;
        AnswerCaptionTextBlock.Visibility = hasCustomAnswer || hasAnswerImage
            ? Visibility.Visible
            : Visibility.Collapsed;
        AnswerTextBlock.Visibility = hasCustomAnswer ? Visibility.Visible : Visibility.Collapsed;
        if (!hasCustomAnswer && !hasAnswerImage)
        {
            ExplanationTextBlock.Margin = new Thickness(0);
        }
    }

    /// <summary>Colors each choice; the self-assessment buttons remain the only recorded result.</summary>
    private void RevealQcmChoices()
    {
        var language = UiResources.CurrentLanguage;
        foreach (var view in _qcmChoices)
        {
            // Freeze the selection without the grayed-out disabled look.
            view.Selector.IsHitTestVisible = false;
            view.Selector.Focusable = false;
            var outcome = CardChoices.Evaluate(view.Choice, view.Selector.IsChecked == true);
            var (styleKey, textKey, brushKey) = outcome switch
            {
                QcmChoiceOutcome.CorrectSelected =>
                    ("QcmChoiceCorrectSelectedStyle", "QcmCorrectSelected", "ReviewGoodTextBrush"),
                QcmChoiceOutcome.IncorrectSelected =>
                    ("QcmChoiceIncorrectSelectedStyle", "QcmIncorrectSelected", "ErrorBrush"),
                QcmChoiceOutcome.CorrectMissed =>
                    ("QcmChoiceCorrectMissedStyle", "QcmCorrectMissed", "ReviewHardTextBrush"),
                _ => ((string?)null, (string?)null, (string?)null)
            };
            if (styleKey is null || textKey is null || brushKey is null)
            {
                continue;
            }

            view.Surface.Style = (Style)FindResource(styleKey);
            view.StatusText.Text = UiText.Get(textKey, language);
            view.StatusText.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            view.StatusText.Visibility = Visibility.Visible;
            AutomationProperties.SetHelpText(view.Selector, view.StatusText.Text);
        }

        QcmSelfAssessmentTextBlock.Visibility = Visibility.Visible;
        if (AnswerTextBlock.Visibility != Visibility.Visible
            && AnswerImage.Visibility != Visibility.Visible
            && AnswerImageErrorTextBlock.Visibility != Visibility.Visible
            && ExplanationTextBlock.Visibility != Visibility.Visible)
        {
            AnswerPanel.Visibility = Visibility.Collapsed;
        }
    }

    public string CardId => _card.Id;

    public bool HasReviewEvent => _reviewEvent is not null;

    public bool HasStorageFailure { get; private set; }

    /// <summary>Gets whether the bubble is already closing (a nested message loop may still be running).</summary>
    public bool IsClosing { get; private set; }

    /// <summary>Closes the bubble unless it is already closing, which WPF would reject.</summary>
    public void CloseIfOpen()
    {
        if (!IsClosing)
        {
            Close();
        }
    }

    internal void CloseAfterCardDeletion()
    {
        _isFinalized = true;
        CloseIfOpen();
    }

    /// <summary>Gets the outcome persisted for this solicitation, if any.</summary>
    public ReviewOutcome? RecordedOutcome { get; private set; }

    /// <summary>Gets the side of the companion where the bubble is displayed.</summary>
    public BubbleSide Side { get; private set; } = BubbleSide.Right;

    /// <summary>Places the bubble inside the work area with its tail aligned to the companion's center.</summary>
    public void PlaceNextTo(ScreenRect companionBounds, ScreenRect workArea)
    {
        _companionBounds = companionBounds;
        _workArea = workArea;
        ApplySize();
        UpdatePlacement();
    }

    public void SetSeriesProgress(long questionNumber, long totalQuestions)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(questionNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(totalQuestions, questionNumber);

        SeriesProgressTextBlock.Text = $"{questionNumber}/{totalQuestions}";
        SeriesProgressTextBlock.Visibility = Visibility.Visible;
    }

    internal void SetSizePercent(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(percent, AppSettings.MinimumDisplaySizePercent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, AppSettings.MaximumDisplaySizePercent);
        _sizePercent = percent;
        ApplySize();
        UpdatePlacement();
    }

    private void ApplySize()
    {
        var scale = _sizePercent / 100d;
        if (_workArea is { } workArea)
        {
            scale = Math.Min(scale, Math.Min(workArea.Width / 412, workArea.Height / 620));
        }

        Width = 412 * scale;
        MaxHeight = 620 * scale;
        BubbleContent.LayoutTransform = new ScaleTransform(scale, scale);
    }

    private void UpdatePlacement()
    {
        if (_companionBounds is not { } companion || _workArea is not { } workArea)
        {
            return;
        }

        var height = ActualHeight > 0 ? ActualHeight : Math.Min(MaxHeight, 240);
        var placement = CompanionLayout.PlaceBubble(
            workArea,
            companion,
            new ScreenSize(Width, height),
            BubbleGap);
        Side = placement.Side;
        TailLeft.Visibility = Side == BubbleSide.Right ? Visibility.Visible : Visibility.Collapsed;
        TailRight.Visibility = Side == BubbleSide.Left ? Visibility.Visible : Visibility.Collapsed;
        Left = placement.Bounds.Left;
        Top = placement.Bounds.Top;
        var scale = ((ScaleTransform)BubbleContent.LayoutTransform).ScaleY;
        var tailOffset = (companion.Top + companion.Height / 2 - Top - height / 2) / scale;
        TailLeft.RenderTransform = new TranslateTransform(0, tailOffset);
        TailRight.RenderTransform = new TranslateTransform(0, tailOffset);
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        NonActivatingWindow.Apply(this);
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdatePlacement();
    }

    private void Window_ContentRendered(object? sender, EventArgs e)
    {
        UpdateQuestionViewportHeight();
        UpdateQuestionScrollIndicator();
        if (_isPreview)
        {
            UpdateReviewLevelLabels(_card.ReviewLevel);
            return;
        }

        if (_reviewEvent is null && !HasStorageFailure)
        {
            StartReview();
        }
    }

    private void StartReview()
    {
        try
        {
            _reviewEvent = _localStore.StartReview(_card.Id, DateTimeOffset.UtcNow);
            UpdateReviewLevelLabels(_reviewEvent.LevelBefore);
        }
        catch (LocalStorageException exception)
        {
            ShowStorageError("ReviewPromptNotSaved", exception);
            CloseIfOpen();
        }
    }

    private void QuestionActions_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateQuestionViewportHeight();
    }

    private void UpdateQuestionViewportHeight()
    {
        var padding = BubbleSurface.Padding;
        var border = BubbleSurface.BorderThickness;
        var availableHeight = 620
            - padding.Top - padding.Bottom - border.Top - border.Bottom
            - QuestionHeader.ActualHeight
            - QuestionActions.ActualHeight
            - QuestionActions.Margin.Top - QuestionActions.Margin.Bottom
            - QuestionContentArea.Margin.Top - QuestionContentArea.Margin.Bottom;
        QuestionScrollViewer.MaxHeight = Math.Max(0, Math.Min(360, availableHeight));
    }

    private void QuestionScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta is <= -Mouse.MouseWheelDeltaForOneLine or >= Mouse.MouseWheelDeltaForOneLine or 0)
        {
            return;
        }

        // WPF scrolls 48 DIPs per event, ignoring the magnitude of precision touchpad deltas.
        const double wheelStep = 48;
        var offset = _pendingQuestionScrollOffset ?? QuestionScrollViewer.VerticalOffset;
        var target = Math.Clamp(
            offset - e.Delta * wheelStep / Mouse.MouseWheelDeltaForOneLine,
            0,
            QuestionScrollViewer.ScrollableHeight);
        _pendingQuestionScrollOffset = target;
        QuestionScrollViewer.ScrollToVerticalOffset(target);
        e.Handled = true;
    }

    private void QuestionScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        _pendingQuestionScrollOffset = null;
        UpdateQuestionScrollIndicator();
    }

    private void QuestionScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateQuestionScrollIndicator();
    }

    private void UpdateQuestionScrollIndicator()
    {
        QuestionScrollIndicator.Visibility =
            QuestionScrollViewer.ScrollableHeight > 0
            && QuestionScrollViewer.VerticalOffset < QuestionScrollViewer.ScrollableHeight - 1
                ? Visibility.Visible
                : Visibility.Collapsed;
    }

    private void RevealAnswer_Click(object sender, RoutedEventArgs e)
    {
        _isAnswerRevealed = true;
        AnswerPanel.Visibility = Visibility.Visible;
        ReviewActionsPanel.Visibility = Visibility.Visible;
        EditCardButton.Visibility = _isPreview ? Visibility.Collapsed : Visibility.Visible;
        RevealAnswerButton.Visibility = Visibility.Collapsed;
        if (_card.Type == CardType.Qcm)
        {
            RevealQcmChoices();
        }
    }

    private void EditCard_Click(object sender, RoutedEventArgs e)
    {
        var editor = new CardEditorWindow(_card, UiResources.CurrentLanguage)
        {
            Owner = this
        };
        if (editor.ShowDialog() != true || editor.EditedContent is not { } content)
        {
            return;
        }

        try
        {
            if (!_localStore.UpdateCard(_card.Id, content, editor.EditedReviewLevel))
            {
                MessageBox.Show(
                    this,
                    UiText.Get("ReviewCardMissing", UiResources.CurrentLanguage),
                    UiText.Get("CardEditorInvalidTitle", UiResources.CurrentLanguage),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                CloseAfterCardDeletion();
                return;
            }

            _card = _card with
            {
                Question = content.Question,
                Answer = content.Answer,
                Explanation = content.Explanation,
                Language = content.Language,
                Tags = content.Tags,
                Type = content.Type,
                Choices = content.Choices,
                ImageData = content.ImageData,
                AnswerImageData = content.AnswerImageData,
                ReviewLevel = editor.EditedReviewLevel
            };
            RefreshCardContent();
            UpdateReviewLevelLabels(editor.EditedReviewLevel);
        }
        catch (LocalStorageException exception)
        {
            ShowStorageError("CardNotSaved", exception);
        }
    }

    private void UpdateReviewLevelLabels(int currentLevel)
    {
        AgainLevelTextBlock.Text = FormatReviewLevel(currentLevel, ReviewOutcome.Again);
        HardLevelTextBlock.Text = FormatReviewLevel(currentLevel, ReviewOutcome.Hard);
        GoodLevelTextBlock.Text = FormatReviewLevel(currentLevel, ReviewOutcome.Good);
        EasyLevelTextBlock.Text = FormatReviewLevel(currentLevel, ReviewOutcome.Easy);
    }

    private string FormatReviewLevel(int currentLevel, ReviewOutcome outcome)
    {
        var nextLevel = ReviewScheduler.CalculateNextLevel(currentLevel, outcome);
        return UiText.Format("ReviewLevelChange", UiResources.CurrentLanguage, currentLevel, nextLevel);
    }

    private void Again_Click(object sender, RoutedEventArgs e)
    {
        FinalizeAndClose(ReviewOutcome.Again);
    }

    private void Hard_Click(object sender, RoutedEventArgs e)
    {
        FinalizeAndClose(ReviewOutcome.Hard);
    }

    private void Good_Click(object sender, RoutedEventArgs e)
    {
        FinalizeAndClose(ReviewOutcome.Good);
    }

    private void Easy_Click(object sender, RoutedEventArgs e)
    {
        FinalizeAndClose(ReviewOutcome.Easy);
    }

    private void AnotherQuestion_Click(object sender, RoutedEventArgs e)
    {
        if (_isPreview)
        {
            CloseIfOpen();
            return;
        }

        AnotherQuestionRequested?.Invoke(this, EventArgs.Empty);
    }

    private void CloseBubble_Click(object sender, RoutedEventArgs e)
    {
        CloseIfOpen();
    }

    private void QuestionImageEnlarge_Click(object sender, RoutedEventArgs e)
    {
        ShowImageLarger(QuestionImage);
    }

    private void AnswerImageEnlarge_Click(object sender, RoutedEventArgs e)
    {
        ShowImageLarger(AnswerImage);
    }

    private void ShowImageLarger(Image image)
    {
        var source = image.Source
            ?? throw new InvalidOperationException("The image preview button is only available for a loaded image.");
        var preview = new ImagePreviewWindow(source) { Owner = this };
        preview.ShowDialog();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        IsClosing = true;
        if (_reviewEvent is not null && !_isFinalized)
        {
            TryFinalize(ReviewOutcome.NoResult);
        }
    }

    private void FinalizeAndClose(ReviewOutcome outcome)
    {
        if (_isPreview || TryFinalize(outcome))
        {
            CloseIfOpen();
        }
    }

    private bool TryFinalize(ReviewOutcome outcome)
    {
        if (_reviewEvent is null || _isFinalized || _isFinalizing)
        {
            return false;
        }

        _isFinalizing = true;
        IsEnabled = false;
        try
        {
            _localStore.CompleteReview(
                _reviewEvent.Id,
                DateTimeOffset.UtcNow,
                outcome);
            _isFinalized = true;
            RecordedOutcome = outcome;
            return true;
        }
        catch (LocalStorageException exception)
        {
            ShowStorageError("ReviewResultNotSaved", exception);
            return false;
        }
        finally
        {
            _isFinalizing = false;
            if (!_isFinalized)
            {
                IsEnabled = true;
            }
        }
    }

    private void ShowStorageError(string operationKey, LocalStorageException exception)
    {
        HasStorageFailure = true;
        StorageErrorDialog.Show(this, operationKey, exception);
    }
}
