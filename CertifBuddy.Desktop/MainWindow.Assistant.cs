using System.Globalization;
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
        PresentNextReviewCard(manual: true);
    }

    private void UpdateAssistantState(bool isActive)
    {
        try
        {
            var settings = _localStore.GetSettings();
            if (isActive
                && (settings.ActivePackageId is not { } activePackageId
                    || !_localStore.GetPackageSummaries().Any(
                        summary => summary.Package.Id == activePackageId
                            && summary.CardCount > 0)))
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
        RefreshAssistantControls();
        if (!_companionDisplayStateMachine.IsHidden)
        {
            DismissScheduledReviewInvitation();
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
        if (_isSystemLocked || _isSystemSuspended)
        {
            _assistantSession.Suspend();
            _presentedCardIds.Clear();
            _activePromptWindow?.CloseIfOpen();
        }
        else
        {
            _assistantSession.Resume();
        }

        RefreshAssistantControls();
    }

    private void RefreshAssistantControls()
    {
        var hasUsablePackage = SelectedPackage is { CardCount: > 0 };
        ActivePackageStatus.Text = SelectedPackage is { } selectedPackage
            ? UiText.Format("ActivePackageStatus", _uiLanguage, selectedPackage.Package.Name)
            : Text("NoActivePackageStatus");
        _companionWindow.IsAssistantActive = _assistantSession.IsActive;
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        AssistantStatus.Text = _assistantSession.IsActive
            ? Text("AssistantStarted")
            : Text("AssistantStopped");
        NextSeriesStatus.Text = GetNextSeriesStatus(hasUsablePackage);
        StartButton.IsEnabled = !_assistantSession.IsActive && hasUsablePackage;
        PauseButton.IsEnabled = _assistantSession.IsActive;
        PresentReviewButton.IsEnabled = hasUsablePackage && _assistantSession.CanPresentManually;
        RefreshCompanionVisibilityButton();
        RefreshCompanionWanderingButton();
    }

    private string GetNextSeriesStatus(bool hasUsablePackage)
    {
        if (!hasUsablePackage)
        {
            return Text("SelectPackageForReview");
        }

        if (!_assistantSession.IsActive)
        {
            return Text("NextSeriesWhenStopped");
        }

        if (_activePromptWindow is { IsClosing: false })
        {
            return _assistantSession.IsSeriesActive
                ? UiText.Format(
                    "SeriesInProgress",
                    _uiLanguage,
                    _assistantSession.QuestionsPresentedInSeries + 1,
                    _assistantSession.SeriesTarget)
                : Text("ManualReviewInProgress");
        }

        if (_assistantSession.IsSeriesActive)
        {
            return Text("NextSeriesQuestionAvailable");
        }

        return _assistantSession.CanPresent
            ? Text("NextSeriesAvailable")
            : UiText.Format(
                "NextSeriesScheduled",
                _uiLanguage,
                _assistantSession.NextPresentationAt.ToLocalTime().ToString(
                    "g",
                    CultureInfo.CurrentCulture));
    }
}
