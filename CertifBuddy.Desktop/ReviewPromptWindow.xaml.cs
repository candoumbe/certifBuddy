using System.ComponentModel;
using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class ReviewPromptWindow : Window
{
    private const double BubbleGap = 2;

    private readonly CardRecord _card;
    private readonly LocalStore _localStore;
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
        AnswerTextBlock.Text = _card.Answer;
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
