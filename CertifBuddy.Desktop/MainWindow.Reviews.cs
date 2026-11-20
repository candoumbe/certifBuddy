using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private ReviewPromptWindow? _activePromptWindow;
    private ReviewInvitationWindow? _reviewInvitationWindow;
    private DateTimeOffset? _reviewInvitationSnoozedUntil;
    private int _reviewSnoozeMinutes = 5;
    private string? _lastReviewCardId;
    private readonly HashSet<string> _presentedCardIds = new(StringComparer.Ordinal);

    private void PresentNextReviewCard(
        bool showNoCardMessage = true,
        bool manual = false,
        bool manualSeries = false,
        bool manualInfinite = false,
        bool allowWhilePaused = false)
    {
        var canPresent = allowWhilePaused
            ? _assistantSession.CanPresentOnceWhilePaused
            : manual || manualSeries || manualInfinite
                ? _assistantSession.CanPresentManually
                : _assistantSession.CanPresent;
        if (_isClosed
            || _isSystemLocked
            || _isSystemSuspended
            || _isTeamsMeetingActive
            || (_pauseDuringTeamsMeetings && !_hasCheckedTeamsMeeting)
            || !canPresent)
        {
            return;
        }

        try
        {
            var reviewPackages = SelectedReviewPackages;
            if (reviewPackages.Length == 0)
            {
                if (showNoCardMessage)
                {
                    MessageBox.Show(
                        Text("SelectPackageForReview"),
                        Text("NoCardsAvailable"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            var reviewPackageIds = reviewPackages
                .Select(package => package.Package.Id)
                .ToArray();
            var cardId = GetNextReviewCardId(reviewPackageIds, _lastReviewCardId);
            if (cardId is null)
            {
                if (_assistantSession.IsContinuousReviewActive)
                {
                    _assistantSession.EndSeries();
                    _presentedCardIds.Clear();
                    RefreshAssistantControls();
                }

                if (showNoCardMessage)
                {
                    MessageBox.Show(
                        Text("NoCardDue"),
                        Text("ReviewCompleted"),
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }

                return;
            }

            CardRecord? card = null;
            PackageRecord? sourcePackage = null;
            foreach (var package in reviewPackages)
            {
                card = _localStore.GetCards(package.Package.Id).FirstOrDefault(
                    candidate => candidate.Id == cardId);
                if (card is null)
                {
                    continue;
                }

                sourcePackage = package.Package;
                break;
            }

            if (card is null || sourcePackage is null)
            {
                throw new LocalStorageException(
                    Text("ReviewCardMissing"),
                    new InvalidOperationException($"Carte introuvable : {cardId}."));
            }

            var canBegin = allowWhilePaused
                ? manualInfinite
                    ? _assistantSession.TryBeginPausedManualInfiniteReview(hasEligibleCard: true)
                    : _assistantSession.TryBeginPausedManualPresentation(hasEligibleCard: true)
                : manualInfinite && !_assistantSession.IsManualInfiniteReview
                    ? _assistantSession.TryBeginManualInfiniteReview(hasEligibleCard: true)
                    : manualSeries
                        ? _assistantSession.TryBeginManualSeriesPresentation(hasEligibleCard: true)
                        : manual
                            ? _assistantSession.TryBeginManualPresentation(hasEligibleCard: true)
                            : _assistantSession.TryBeginPresentation(hasEligibleCard: true);
            if (!canBegin)
            {
                return;
            }

            if (!manual || manualSeries || manualInfinite || _assistantSession.IsManualInfiniteReview)
            {
                if (_assistantSession.QuestionsPresentedInSeries == 0)
                {
                    _presentedCardIds.Clear();
                }

                _presentedCardIds.Add(card.Id);
            }

            RefreshAssistantControls();
            ShowReviewBubble(
                card,
                reviewPackages.Length > 1 ? sourcePackage.Name : null);
        }
        catch (LocalStorageException exception)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            RefreshAssistantControls();
            ShowPackageStorageError("ReviewPromptNotSaved", exception);
        }
    }

    private string? GetNextReviewCardId(IReadOnlyCollection<string> packageIds, string? lastCardId)
    {
        var excludedCardIds = _assistantSession.IsContinuousReviewActive
            ? _presentedCardIds
            : null;
        var cardId = _localStore.GetNextReviewCardId(
            packageIds,
            DateTimeOffset.UtcNow,
            lastCardId,
            excludedCardIds);
        if (cardId is not null
            || !_assistantSession.IsManualInfiniteReview
            || _presentedCardIds.Count == 0)
        {
            return cardId;
        }

        _presentedCardIds.Clear();
        return _localStore.GetNextReviewCardId(packageIds, DateTimeOffset.UtcNow, lastCardId);
    }

    private void RefreshScheduledReviewInvitation()
    {
        if (_reviewInvitationSnoozedUntil is { } snoozedUntil)
        {
            if (DateTimeOffset.UtcNow < snoozedUntil)
            {
                return;
            }

            _reviewInvitationSnoozedUntil = null;
        }

        if (HasEligibleScheduledReviewCard())
        {
            _companionDisplayStateMachine.TryShowInvitation();
            return;
        }

        DismissScheduledReviewInvitation();
    }

    private bool HasEligibleScheduledReviewCard()
    {
        if (_isClosed
            || _isSystemLocked
            || _isSystemSuspended
            || !_assistantSession.CanPresent
            || _assistantSession.IsContinuousReviewActive
            || _companionDisplayStateMachine.IsQuestionDisplayed
            || _activePromptWindow is not null)
        {
            return false;
        }

        try
        {
            var reviewPackageIds = SelectedReviewPackages
                .Select(package => package.Package.Id)
                .ToArray();
            return reviewPackageIds.Length > 0
                && _localStore.GetNextReviewCardId(
                    reviewPackageIds,
                    DateTimeOffset.UtcNow,
                    _lastReviewCardId,
                    _assistantSession.IsSeriesActive ? _presentedCardIds : null) is not null;
        }
        catch (LocalStorageException exception)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            DismissScheduledReviewInvitation();
            RefreshAssistantControls();
            ShowPackageStorageError("ReviewPromptNotSaved", exception);
            return false;
        }
    }

    private void ShowReviewInvitationWindow()
    {
        if (_reviewInvitationWindow is not null
            || !_companionDisplayStateMachine.IsInvitationDisplayed)
        {
            return;
        }

        var snoozeMinutes = _reviewSnoozeMinutes;
        var invitation = new ReviewInvitationWindow(
            snoozeMinutes,
            UiText.Format("SnoozeReview", _uiLanguage, snoozeMinutes));
        invitation.ShowRequested += ReviewInvitation_ShowRequested;
        invitation.Snoozed += ReviewInvitation_Snoozed;
        invitation.IsVisibleChanged += (_, _) => _companionWindow.IsInvitationDisplayed = invitation.IsVisible;
        invitation.Closed += (_, _) => ReviewInvitation_Closed(invitation);
        invitation.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _reviewInvitationWindow = invitation;
        invitation.Show();
    }

    private void ToggleReviewInvitationWindow()
    {
        if (_reviewInvitationWindow is not { } invitation)
        {
            ShowReviewInvitationWindow();
            return;
        }

        if (invitation.IsVisible)
        {
            invitation.Hide();
            return;
        }

        invitation.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        invitation.Show();
    }

    private void ReviewInvitation_Snoozed(object? sender, EventArgs e)
    {
        if (sender is not ReviewInvitationWindow invitation
            || !ReferenceEquals(_reviewInvitationWindow, invitation))
        {
            return;
        }

        _reviewInvitationSnoozedUntil = DateTimeOffset.UtcNow.AddMinutes(invitation.SnoozeMinutes);
        DismissScheduledReviewInvitation();
        if (!_keepCompanionVisibleAfterSeries)
        {
            CompanionWindow_HideRequested();
        }
    }

    private void ReviewInvitation_ShowRequested(object? sender, EventArgs e)
    {
        if (sender is not ReviewInvitationWindow invitation
            || !ReferenceEquals(_reviewInvitationWindow, invitation))
        {
            return;
        }

        _reviewInvitationSnoozedUntil = null;
        DismissScheduledReviewInvitation();
        if (HasEligibleScheduledReviewCard())
        {
            PresentNextReviewCard(showNoCardMessage: false);
        }
    }

    private void ReviewInvitation_Closed(ReviewInvitationWindow invitation)
    {
        if (!ReferenceEquals(_reviewInvitationWindow, invitation))
        {
            return;
        }

        _reviewInvitationWindow = null;
        invitation.ShowRequested -= ReviewInvitation_ShowRequested;
        invitation.Snoozed -= ReviewInvitation_Snoozed;
        _companionDisplayStateMachine.DismissInvitation();
    }

    private void DismissScheduledReviewInvitation()
    {
        _companionDisplayStateMachine.DismissInvitation();
        CloseReviewInvitationWindow();
    }

    private void CloseReviewInvitationWindow()
    {
        var invitation = _reviewInvitationWindow;
        _reviewInvitationWindow = null;
        if (invitation is null)
        {
            return;
        }

        invitation.ShowRequested -= ReviewInvitation_ShowRequested;
        invitation.Snoozed -= ReviewInvitation_Snoozed;
        invitation.Close();
    }

    private void ShowReviewBubble(CardRecord card, string? packageName)
    {
        var solicitationId = Guid.NewGuid().ToString("N");
        var promptWindow = new ReviewPromptWindow(card, _localStore, packageName);
        if (_assistantSession.IsContinuousReviewActive)
        {
            promptWindow.SetReviewCounter(
                _assistantSession.QuestionsPresentedInSeries + 1,
                _assistantSession.IsManualInfiniteReview ? null : _assistantSession.SeriesTarget);
        }

        promptWindow.SetSizePercent(_bubbleSizePercent);
        promptWindow.AnotherQuestionRequested += ReviewBubble_AnotherQuestionRequested;
        promptWindow.HideRequested += ReviewBubble_HideRequested;
        promptWindow.Closed += (_, _) => ReviewBubble_Closed(promptWindow, promptWindow.CardId, solicitationId);
        _activePromptWindow = promptWindow;
        CloseBubblePreview();
        _characterStateMachine.BeginQuestion(solicitationId);
        _companionDisplayStateMachine.BeginQuestion();
        _companionWindow.IsQuestionDisplayed = true;
        try
        {
            if (!_companionWindow.IsVisible)
            {
                _companionWindow.Show();
            }

            promptWindow.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
            promptWindow.Show();
            RefreshAssistantControls();
        }
        catch
        {
            _activePromptWindow = null;
            promptWindow.AnotherQuestionRequested -= ReviewBubble_AnotherQuestionRequested;
            promptWindow.HideRequested -= ReviewBubble_HideRequested;
            RefreshBubblePreviewControls();
            _companionWindow.IsQuestionDisplayed = false;
            _companionDisplayStateMachine.CompleteQuestion();
            _characterStateMachine.CompleteSolicitation(solicitationId, null);
            _assistantSession.CompletePresentation(hasMoreEligibleCards: false);
            throw;
        }
    }

    private void ReviewBubble_HideRequested(object? sender, EventArgs e)
    {
        if (sender is ReviewPromptWindow promptWindow)
        {
            HideReviewPrompt(promptWindow);
        }
    }

    private void ToggleReviewPromptVisibility()
    {
        if (_activePromptWindow is not { IsClosing: false } promptWindow)
        {
            return;
        }

        if (promptWindow.IsVisible)
        {
            HideReviewPrompt(promptWindow);
            return;
        }

        if (_isSystemLocked || _isSystemSuspended || _isTeamsMeetingActive || _isClosed)
        {
            return;
        }

        _companionWindow.IsQuestionDisplayed = true;
        promptWindow.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        promptWindow.Show();
        RefreshAssistantControls();
    }

    private void HideReviewPrompt(ReviewPromptWindow promptWindow)
    {
        if (!ReferenceEquals(_activePromptWindow, promptWindow) || promptWindow.IsClosing)
        {
            return;
        }

        if (_assistantSession.IsManualInfiniteReview)
        {
            _assistantSession.EndSeries();
            _presentedCardIds.Clear();
            promptWindow.SetReviewCounter(1);
        }
        else if (_assistantSession.IsSeriesActive && _assistantSession.SeriesTarget > 1)
        {
            // A hidden question would block the series and the next schedule indefinitely:
            // dismissing it abandons the series, which restarts from 1 at the next one.
            // Closing is deferred because this may run inside the window's Closing event.
            Dispatcher.BeginInvoke(promptWindow.CloseIfOpen);
            return;
        }

        _companionWindow.IsQuestionDisplayed = false;
        promptWindow.Hide();
        RefreshAssistantControls();
    }

    private void ReviewBubble_AnotherQuestionRequested(object? sender, EventArgs e)
    {
        if (sender is not ReviewPromptWindow promptWindow
            || !ReferenceEquals(_activePromptWindow, promptWindow)
            || (!_assistantSession.IsActive && !_assistantSession.IsManualPresentationInProgress)
            || _isSystemLocked || _isSystemSuspended || _isTeamsMeetingActive || _isClosed)
        {
            return;
        }

        try
        {
            var packages = SelectedReviewPackages;
            var excluded = new HashSet<string>(_presentedCardIds, StringComparer.Ordinal)
            {
                promptWindow.CardId
            };
            var packageIds = packages.Select(package => package.Package.Id).ToArray();
            var nextCardId = _localStore.GetNextReviewCardId(
                packageIds,
                DateTimeOffset.UtcNow,
                promptWindow.CardId,
                excluded);
            var wrappedInfiniteReview = false;
            if (nextCardId is null && _assistantSession.IsManualInfiniteReview)
            {
                wrappedInfiniteReview = true;
                nextCardId = _localStore.GetNextReviewCardId(
                    packageIds,
                    DateTimeOffset.UtcNow,
                    promptWindow.CardId,
                    new HashSet<string>(StringComparer.Ordinal) { promptWindow.CardId });
            }

            if (nextCardId is null)
            {
                MessageBox.Show(promptWindow, Text("NoOtherQuestion"), Text("NoCardsAvailable"),
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            foreach (var package in packages)
            {
                var nextCard = _localStore.GetCards(package.Package.Id)
                    .FirstOrDefault(card => card.Id == nextCardId);
                if (nextCard is null)
                {
                    continue;
                }

                var previousCardId = promptWindow.CardId;
                if (promptWindow.ReplaceCard(nextCard, packages.Length > 1 ? package.Package.Name : null))
                {
                    _lastReviewCardId = previousCardId;
                    if (wrappedInfiniteReview)
                    {
                        _presentedCardIds.Clear();
                    }

                    _presentedCardIds.Add(previousCardId);
                    _presentedCardIds.Add(nextCardId);
                    RefreshStatistics();
                    RefreshAssistantControls();
                }

                return;
            }

            throw new LocalStorageException(Text("ReviewCardMissing"),
                new InvalidOperationException($"Carte introuvable : {nextCardId}."));
        }
        catch (LocalStorageException exception)
        {
            ShowPackageStorageError("ReviewPromptNotSaved", exception);
        }
    }

    private void ReviewBubble_Closed(ReviewPromptWindow promptWindow, string cardId, string solicitationId)
    {
        if (!ReferenceEquals(_activePromptWindow, promptWindow))
        {
            return;
        }

        _activePromptWindow = null;
        promptWindow.AnotherQuestionRequested -= ReviewBubble_AnotherQuestionRequested;
        promptWindow.HideRequested -= ReviewBubble_HideRequested;
        RefreshBubblePreviewControls();
        _companionWindow.IsQuestionDisplayed = false;
        var hasMoreEligibleCards = false;
        if (!_isClosed
            && !promptWindow.HasStorageFailure
            && promptWindow.RecordedOutcome is { } outcome
            && outcome != ReviewOutcome.NoResult
            && _assistantSession.IsContinuousReviewActive
            && !_assistantSession.WillEndSeriesAfterCurrentPresentation)
        {
            try
            {
                var reviewPackageIds = SelectedReviewPackages
                    .Select(package => package.Package.Id)
                    .ToArray();
                hasMoreEligibleCards = reviewPackageIds.Length > 0
                    && GetNextReviewCardId(reviewPackageIds, cardId) is not null;
            }
            catch (LocalStorageException exception)
            {
                _reviewTimer.Stop();
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                RefreshAssistantControls();
                ShowPackageStorageError("ReviewPromptNotSaved", exception);
            }
        }

        var wasContinuousReviewActive = _assistantSession.IsContinuousReviewActive;
        var wasManualPresentation = _assistantSession.IsManualPresentationInProgress;
        _assistantSession.CompletePresentation(
            promptWindow.RecordedOutcome ?? ReviewOutcome.NoResult,
            hasMoreEligibleCards);
        var seriesEnded = wasContinuousReviewActive && !_assistantSession.IsContinuousReviewActive;
        if (seriesEnded || !wasContinuousReviewActive)
        {
            _presentedCardIds.Clear();
        }

        if (_isClosed)
        {
            return;
        }

        RefreshAssistantControls();
        if (promptWindow.HasReviewEvent)
        {
            _lastReviewCardId = cardId;
        }

        _companionDisplayStateMachine.CompleteQuestion();
        _characterStateMachine.CompleteSolicitation(solicitationId, promptWindow.RecordedOutcome);
        if ((seriesEnded || (wasManualPresentation && !wasContinuousReviewActive))
            && !_keepCompanionVisibleAfterSeries
            && !promptWindow.HasStorageFailure)
        {
            CompanionWindow_HideRequested();
        }

        if (promptWindow.HasStorageFailure)
        {
            _reviewTimer.Stop();
            _assistantSession.Pause();
            _presentedCardIds.Clear();
            RefreshAssistantControls();
        }

        RefreshStatistics();
    }
}
