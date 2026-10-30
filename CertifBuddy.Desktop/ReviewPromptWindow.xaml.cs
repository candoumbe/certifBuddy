using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class ReviewPromptWindow : Window
{
    private const double BubbleGap = 2;

    private readonly CardRecord _card;
    private readonly LocalStore _localStore;
    private readonly List<QcmChoiceView> _qcmChoices = [];
    private ReviewEvent? _reviewEvent;
    private bool _isFinalizing;
    private bool _isFinalized;
    private ScreenRect? _companionBounds;
    private ScreenRect? _workArea;

    public ReviewPromptWindow(CardRecord card, LocalStore localStore, string? packageName = null)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        InitializeComponent();
        QuestionTextBlock.Text = _card.Question;
        QuestionTextBlock.Visibility = string.IsNullOrWhiteSpace(_card.Question)
            ? Visibility.Collapsed
            : Visibility.Visible;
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

        if (!string.IsNullOrWhiteSpace(packageName))
        {
            PackageOriginTextBlock.Text = UiText.Format(
                "ReviewPackageOrigin",
                UiResources.CurrentLanguage,
                packageName);
            PackageOriginTextBlock.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(_card.Explanation))
        {
            ExplanationTextBlock.Text = _card.Explanation;
            ExplanationTextBlock.Visibility = Visibility.Visible;
        }

        if (_card.Type == CardType.Qcm)
        {
            BuildQcmChoices();
        }
    }

    private sealed record QcmChoiceView(
        CardChoice Choice,
        Border Surface,
        System.Windows.Controls.Primitives.ToggleButton Selector,
        TextBlock StatusText);

    private void BuildQcmChoices()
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

    /// <summary>Gets whether the user asked to pause the assistant from the bubble.</summary>
    public bool PauseRequested { get; private set; }

    /// <summary>Gets the side of the companion where the bubble is displayed.</summary>
    public BubbleSide Side { get; private set; } = BubbleSide.Right;

    /// <summary>Places the bubble beside the companion, entirely inside the work area.</summary>
    public void PlaceNextTo(ScreenRect companionBounds, ScreenRect workArea)
    {
        _companionBounds = companionBounds;
        _workArea = workArea;
        UpdatePlacement();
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
        try
        {
            _reviewEvent = _localStore.StartReview(_card.Id, DateTimeOffset.UtcNow);
            UpdateReviewDelayLabels(_reviewEvent.LevelBefore);
        }
        catch (LocalStorageException exception)
        {
            ShowStorageError("ReviewPromptNotSaved", exception);
            CloseIfOpen();
        }
    }

    private void RevealAnswer_Click(object sender, RoutedEventArgs e)
    {
        AnswerPanel.Visibility = Visibility.Visible;
        ReviewActionsPanel.Visibility = Visibility.Visible;
        RevealAnswerButton.Visibility = Visibility.Collapsed;
        if (_card.Type == CardType.Qcm)
        {
            RevealQcmChoices();
        }
    }

    private void UpdateReviewDelayLabels(int currentLevel)
    {
        AgainDelayTextBlock.Text = FormatReviewDelay(
            ReviewScheduler.GetNextReviewDelay(currentLevel, ReviewOutcome.Again));
        HardDelayTextBlock.Text = FormatReviewDelay(
            ReviewScheduler.GetNextReviewDelay(currentLevel, ReviewOutcome.Hard));
        GoodDelayTextBlock.Text = FormatReviewDelay(
            ReviewScheduler.GetNextReviewDelay(currentLevel, ReviewOutcome.Good));
        EasyDelayTextBlock.Text = FormatReviewDelay(
            ReviewScheduler.GetNextReviewDelay(currentLevel, ReviewOutcome.Easy));
    }

    private string FormatReviewDelay(TimeSpan delay)
    {
        var language = UiResources.CurrentLanguage;
        if (delay.TotalMinutes < 60)
        {
            return UiText.Format("ReviewDelayMinutes", language, (int)delay.TotalMinutes);
        }

        if (delay.TotalHours < 24)
        {
            return UiText.Format("ReviewDelayHours", language, (int)delay.TotalHours);
        }

        var days = (int)delay.TotalDays;
        return UiText.Format(days == 1 ? "ReviewDelayDay" : "ReviewDelayDays", language, days);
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

    private void Pass_Click(object sender, RoutedEventArgs e)
    {
        FinalizeAndClose(ReviewOutcome.Passed);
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

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        PauseRequested = true;
        CloseIfOpen();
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
        if (TryFinalize(outcome))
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
