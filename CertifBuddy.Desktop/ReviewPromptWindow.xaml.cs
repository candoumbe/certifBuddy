using System.ComponentModel;
using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class ReviewPromptWindow : Window
{
    private readonly CardRecord _card;
    private readonly LocalStore _localStore;
    private ReviewEvent? _reviewEvent;
    private bool _isFinalizing;
    private bool _isFinalized;

    public ReviewPromptWindow(CardRecord card, LocalStore localStore)
    {
        _card = card ?? throw new ArgumentNullException(nameof(card));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        InitializeComponent();
        QuestionTextBlock.Text = _card.Question;
        AnswerTextBlock.Text = _card.Answer;
        if (!string.IsNullOrWhiteSpace(_card.Explanation))
        {
            ExplanationTextBlock.Text = _card.Explanation;
            ExplanationTextBlock.Visibility = Visibility.Visible;
        }
    }

    public bool HasReviewEvent => _reviewEvent is not null;

    private void Window_ContentRendered(object? sender, EventArgs e)
    {
        try
        {
            _reviewEvent = _localStore.StartReview(_card.Id, DateTimeOffset.UtcNow);
        }
        catch (LocalStorageException exception)
        {
            ShowStorageError("ReviewPromptNotSaved", exception);
            Close();
        }
    }

    private void RevealAnswer_Click(object sender, RoutedEventArgs e)
    {
        AnswerPanel.Visibility = Visibility.Visible;
        ReviewActionsPanel.Visibility = Visibility.Visible;
        RevealAnswerButton.IsEnabled = false;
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

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_reviewEvent is not null && !_isFinalized)
        {
            TryFinalize(ReviewOutcome.NoResult);
        }
    }

    private void FinalizeAndClose(ReviewOutcome outcome)
    {
        if (TryFinalize(outcome))
        {
            DialogResult = true;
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
        MessageBox.Show(
            $"{UiText.Get(operationKey, UiResources.CurrentLanguage)}{Environment.NewLine}"
            + UiText.Format(
                "StorageDiagnostic",
                UiResources.CurrentLanguage,
                exception.InnerException?.Message ?? exception.Message),
            UiText.Get("StorageErrorTitle", UiResources.CurrentLanguage),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
    }
}
