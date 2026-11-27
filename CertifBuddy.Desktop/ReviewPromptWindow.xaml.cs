using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class ReviewPromptWindow : Window
{
    private const double BubbleBaseWidth = 500;
    private const double BubbleGap = 2;

    private CardRecord _card;
    private readonly LocalStore _localStore;
    private ReviewEvent? _reviewEvent;
    private bool _isFinalizing;
    private bool _isFinalized;
    private bool _isClosingPermanently;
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
        CardContent.Card = _card;
        CardContent.SetPackageName(packageName);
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

    public event EventHandler? HideRequested;

    internal bool ReplaceCard(CardRecord card, string? packageName)
    {
        ArgumentNullException.ThrowIfNull(card);
        if (!TryFinalize(ReviewOutcome.Passed))
        {
            return false;
        }

        _card = card;
        _reviewEvent = null;
        CardContent.ShowAnswer = false;
        _isFinalized = false;
        RecordedOutcome = null;
        IsEnabled = true;
        CardContent.Card = _card;
        CardContent.SetPackageName(packageName);
        RevealAnswerButton.Visibility = Visibility.Visible;
        ReviewActionsPanel.Visibility = Visibility.Collapsed;
        EditCardButton.Visibility = Visibility.Collapsed;
        QuestionScrollViewer.ScrollToTop();
        StartReview();
        return !HasStorageFailure;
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
            _isClosingPermanently = true;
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

    /// <summary>
    /// Shows the question number; with a known series size it reads "n/total" and is always
    /// visible, otherwise (infinite review) only the number is shown from the second question.
    /// </summary>
    public void SetReviewCounter(long questionNumber, long? totalQuestions = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(questionNumber);

        if (totalQuestions is { } total)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(total, questionNumber);
            ReviewCounterTextBlock.Text = string.Create(
                CultureInfo.InvariantCulture, $"{questionNumber}/{total}");
            ReviewCounterTextBlock.Visibility = Visibility.Visible;
            return;
        }

        ReviewCounterTextBlock.Text = questionNumber.ToString(CultureInfo.InvariantCulture);
        ReviewCounterTextBlock.Visibility = questionNumber >= 2
            ? Visibility.Visible
            : Visibility.Collapsed;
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
            scale = Math.Min(scale, Math.Min(workArea.Width / BubbleBaseWidth, workArea.Height / 620));
        }

        Width = BubbleBaseWidth * scale;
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
        CardContent.ShowAnswer = true;
        ReviewActionsPanel.Visibility = Visibility.Visible;
        EditCardButton.Visibility = _isPreview || _card.DeckContent is not null
            ? Visibility.Collapsed : Visibility.Visible;
        RevealAnswerButton.Visibility = Visibility.Collapsed;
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
            if (!_localStore.UpdateCard(_card.Id, content, editor.EditedReviewLevel, requirePlainActive: true))
            {
                MessageBox.Show(
                    this,
                    UiText.Get("CardEditStale", UiResources.CurrentLanguage),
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
            CardContent.Card = _card;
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
        if (_isPreview)
        {
            CloseIfOpen();
            return;
        }

        HideRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_isClosingPermanently && !_isPreview)
        {
            e.Cancel = true;
            HideRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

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
