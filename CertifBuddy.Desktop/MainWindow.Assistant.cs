using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private readonly DispatcherTimer _reviewTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _isSystemLocked;
    private bool _isSystemSuspended;

    private void StartAssistant_Click(object sender, RoutedEventArgs e)
    {
        StartAssistant();
    }

    private void StartAssistant()
    {
        if (_isTeamsMeetingActive || (_pauseDuringTeamsMeetings && !_hasCheckedTeamsMeeting))
        {
            return;
        }

        UpdateAssistantState(isActive: true);
        if (_assistantSession.IsActive)
        {
            PresentNextReviewCard();
        }
    }

    private void PauseAssistant_Click(object sender, RoutedEventArgs e)
    {
        UpdateAssistantState(isActive: false);
    }

    private void PresentReview_Click(object sender, RoutedEventArgs e)
    {
        PresentManualReview();
    }

    private void PresentManualReview(bool companionClick = false)
    {
        if (companionClick && !_assistantSession.IsActive)
        {
            PresentNextReviewCard(
                manual: _clickReviewMode != ManualReviewMode.Infinite,
                manualInfinite: _clickReviewMode == ManualReviewMode.Infinite,
                allowWhilePaused: true);
            return;
        }

        PresentNextReviewCard(
            manual: _clickReviewMode == ManualReviewMode.OneQuestion,
            manualSeries: _clickReviewMode == ManualReviewMode.Series,
            manualInfinite: _clickReviewMode == ManualReviewMode.Infinite);
    }

    private void UpdateAssistantState(bool isActive)
    {
        try
        {
            var settings = _localStore.GetSettings();
            if (isActive
                && !SelectedReviewPackages.Any())
            {
                MessageBox.Show(
                    Text("SelectPackageForReview"),
                    Text("ActivationFailed"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                RefreshAssistantControls();
                return;
            }

            _localStore.SaveSettings(settings with { AssistantEnabled = isActive });
            if (isActive)
            {
                _assistantSession.StartImmediately();
                _reviewTimer.Start();
            }
            else
            {
                _assistantSession.Pause();
                _presentedCardIds.Clear();
                _activePromptWindow?.CloseIfOpen();
            }

            RefreshAssistantControls();
        }
        catch (LocalStorageException exception)
        {
            StorageErrorDialog.Show(this, "AssistantSettingsFailure", exception);
        }
    }

    private void ReviewTimer_Tick(object? sender, EventArgs e)
    {
        if (_pauseDuringTeamsMeetings && !_hasCheckedTeamsMeeting)
        {
            return;
        }

        if (_isSystemLocked)
        {
            return;
        }

        RefreshAssistantControls();
        if (_assistantSession.IsContinuousReviewActive)
        {
            DismissScheduledReviewInvitation();
            if (_companionDisplayStateMachine.IsHidden)
            {
                _companionDisplayStateMachine.Show();
            }

            if (_assistantSession.CanPresent)
            {
                PresentNextReviewCard(showNoCardMessage: false);
            }

            return;
        }

        RefreshScheduledReviewInvitation();
    }

    private void SystemEvents_SessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        var isLocked = e.Reason switch
        {
            SessionSwitchReason.SessionLock
                or SessionSwitchReason.RemoteDisconnect
                or SessionSwitchReason.ConsoleDisconnect => true,
            SessionSwitchReason.SessionUnlock
                or SessionSwitchReason.SessionLogon
                or SessionSwitchReason.RemoteConnect
                or SessionSwitchReason.ConsoleConnect => false,
            _ => (bool?)null
        };
        if (isLocked is not { } locked)
        {
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_isClosed)
            {
                return;
            }

            _isSystemLocked = locked;
            UpdateSystemAvailability();
        }));
    }

    private void SystemEvents_PowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        var isSuspended = e.Mode switch
        {
            PowerModes.Suspend => true,
            PowerModes.Resume => false,
            _ => (bool?)null
        };
        if (isSuspended is not { } suspended)
        {
            return;
        }

        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_isClosed)
            {
                return;
            }

            _isSystemSuspended = suspended;
            UpdateSystemAvailability();
        }));
    }

    private void UpdateSystemAvailability()
    {
        if (_isSystemSuspended || _isTeamsMeetingActive)
        {
            _assistantSession.Suspend();
            _presentedCardIds.Clear();
            _activePromptWindow?.CloseIfOpen();
        }
        else
        {
            _assistantSession.Resume();
        }

        if (_isSystemLocked)
        {
            DismissScheduledReviewInvitation();
        }

        RefreshAssistantControls();
    }

    private void RefreshAssistantControls()
    {
        var reviewPackages = SelectedReviewPackages;
        var hasUsablePackage = reviewPackages.Length > 0;
        AssistantStatus.Text = Text(_isTeamsMeetingActive
            ? "AssistantPausedForTeams"
            : _assistantSession.IsActive ? "AssistantRunning" : "AssistantStopped");
        ActivePackageStatus.Text = reviewPackages.Length switch
        {
            0 => Text("NoActivePackageStatus"),
            1 => UiText.Format(
                "ActivePackageStatus",
                _uiLanguage,
                reviewPackages[0].Package.Name),
            _ => UiText.Format(
                "ReviewPackagesStatus",
                _uiLanguage,
                string.Join(", ", reviewPackages.Select(package => package.Package.Name)))
        };
        NextSeriesStatus.Text = GetNextSeriesStatus(hasUsablePackage);
        HomeReviewSummary.Text = _reviewScheduleSummary;
        _nextQuestionCountdown = GetReviewInvitationSnoozeCountdown()
            ?? (hasUsablePackage && _assistantSession.IsActive
                && _activePromptWindow is not { IsClosing: false }
                    ? _assistantSession.CanPresent
                        ? Text("NextSeriesQuestionAvailable")
                        : GetNextQuestionCountdown()
                    : null);
        _companionWindow.SetNextQuestionCountdown(_nextQuestionCountdown);
        HomePackageHint.Visibility = hasUsablePackage ? Visibility.Collapsed : Visibility.Visible;
        _companionWindow.IsAssistantActive = _assistantSession.IsActive;
        _companionWindow.IsContinuousReviewActive = _assistantSession.IsContinuousReviewActive;
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        var isDetectingAtStartup = _pauseDuringTeamsMeetings && !_hasCheckedTeamsMeeting;
        var manualReviewUnavailableReason = GetManualReviewUnavailableReason(
            hasUsablePackage,
            isDetectingAtStartup);
        StartButton.IsEnabled = !_isTeamsMeetingActive && !isDetectingAtStartup
            && !_assistantSession.IsActive && hasUsablePackage;
        PauseButton.IsEnabled = _assistantSession.IsActive || _isTeamsMeetingActive;
        PresentReviewButton.IsEnabled = manualReviewUnavailableReason is null;
        PresentReviewAvailabilityStatus.Text = manualReviewUnavailableReason ?? string.Empty;
        PresentReviewAvailabilityStatus.Visibility = manualReviewUnavailableReason is null
            ? Visibility.Collapsed
            : Visibility.Visible;
        RefreshCompanionVisibilityButton();
        RefreshCompanionWanderingMenu();
    }

    private string? GetManualReviewUnavailableReason(bool hasUsablePackage, bool isDetectingAtStartup)
    {
        if (isDetectingAtStartup)
        {
            return Text("TeamsDetectionInProgress");
        }

        if (!hasUsablePackage)
        {
            return Text("SelectPackageForReview");
        }

        if (!_assistantSession.IsActive)
        {
            return Text(_isTeamsMeetingActive
                ? "AssistantPausedForTeams"
                : "ManualReviewRequiresAssistant");
        }

        if (!_assistantSession.CanPresentManually)
        {
            return Text("ManualReviewAlreadyInProgress");
        }

        return null;
    }

    private string GetNextSeriesStatus(bool hasUsablePackage)
    {
        if (_isTeamsMeetingActive)
        {
            return Text("AssistantPausedForTeams");
        }

        if (!hasUsablePackage)
        {
            return Text("SelectPackageForReview");
        }

        if (_activePromptWindow is { IsClosing: false })
        {
            if (_assistantSession.IsManualInfiniteReview)
            {
                return Text("InfiniteReviewInProgress");
            }

            return _assistantSession.IsSeriesActive
                ? UiText.Format(
                    "SeriesInProgress",
                    _uiLanguage,
                    _assistantSession.QuestionsPresentedInSeries + 1,
                    _assistantSession.SeriesTarget)
                : Text("ManualReviewInProgress");
        }

        if (!_assistantSession.IsActive)
        {
            return Text("AssistantStopped");
        }

        if (_assistantSession.IsManualInfiniteReview)
        {
            return Text("InfiniteReviewInProgress");
        }

        if (_assistantSession.IsSeriesActive)
        {
            return Text("NextSeriesQuestionAvailable");
        }

        return _assistantSession.CanPresent
            ? Text("NextSeriesAvailable")
            : GetNextQuestionCountdown();
    }

    private string GetNextQuestionCountdown()
    {
        var countdown = FormatCountdown(_assistantSession.TimeUntilNextPresentation);
        return UiText.Format("NextQuestionScheduled", _uiLanguage, countdown);
    }

    private static string FormatCountdown(TimeSpan remaining)
    {
        var totalSeconds = Math.Max(0L, (long)Math.Ceiling(remaining.TotalSeconds));
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds / 60 % 60;
        var seconds = totalSeconds % 60;
        return $"{hours:00}:{minutes:00}:{seconds:00}";
    }

    private string? GetReviewInvitationSnoozeCountdown()
    {
        if (_reviewInvitationSnoozedUntil is not { } snoozedUntil)
        {
            return null;
        }

        var totalSeconds = Math.Max(
            0L,
            (long)Math.Ceiling((snoozedUntil - DateTimeOffset.UtcNow).TotalSeconds));
        if (totalSeconds == 0)
        {
            return null;
        }

        var countdown = FormatCountdown(TimeSpan.FromSeconds(totalSeconds));
        return UiText.Format("SnoozedReviewRemaining", _uiLanguage, countdown);
    }
}
