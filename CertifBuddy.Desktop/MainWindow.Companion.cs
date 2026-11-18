using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _companionWanderingEnabled;

    private void CompanionVisibility_Click(object sender, RoutedEventArgs e) =>
        ToggleCompanionVisibility();

    private void ToggleCompanionVisibility()
    {
        if (_companionDisplayStateMachine.IsHidden)
        {
            if (!_isTeamsMeetingActive)
            {
                _companionDisplayStateMachine.Show();
            }
        }
        else
        {
            CompanionWindow_HideRequested();
        }
    }

    private void CompanionWandering_Changed(object sender, RoutedEventArgs e)
    {
        if (_isRefreshingPreferences)
        {
            return;
        }

        SetCompanionWandering(CompanionWanderingToggle.IsChecked == true);
    }

    private void CompanionWindow_WanderingToggleRequested() => ToggleCompanionWandering();

    private void ToggleCompanionWandering() =>
        SetCompanionWandering(!_companionWanderingEnabled);

    private void SetCompanionWandering(bool enabled)
    {
        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { CompanionWanderingEnabled = enabled });
            _companionWanderingEnabled = enabled;
            _companionWindow.IsWanderingEnabled = enabled;
            RefreshCompanionWanderingMenu();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
            RefreshCompanionWanderingToggle();
        }
    }

    /// <summary>
    private void CompanionDisplayStateMachine_StateChanged(CompanionDisplayState state)
    {
        _companionWindow.IsInvitationDisplayed = _companionDisplayStateMachine.IsInvitationDisplayed;
        _companionWindow.SetCompanionVisible(ShouldShowCompanion);
        if (state == CompanionDisplayState.Invitation)
        {
            ShowReviewInvitationWindow();
        }
        else
        {
            CloseReviewInvitationWindow();
        }

        RefreshCompanionVisibilityButton();
    }

    private void CompanionWindow_PositionCommitted(string monitorDeviceId, NormalizedPosition position)
    {
        try
        {
            _localStore.SaveCompanionPosition(monitorDeviceId, position);
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
        }
    }

    private void CompanionWindow_BoundsChanged()
    {
        _reviewInvitationWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _activePromptWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _bubblePreviewWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
    }

    private void CompanionWindow_ClickRequested()
    {
        if (_companionDisplayStateMachine.State == CompanionDisplayState.Invitation)
        {
            ToggleReviewInvitationWindow();
            return;
        }

        if (_companionDisplayStateMachine.State == CompanionDisplayState.Question)
        {
            ToggleReviewPromptVisibility();
            return;
        }

        if (_reviewInvitationSnoozedUntil is { } snoozedUntil
            && DateTimeOffset.UtcNow < snoozedUntil)
        {
            if (HasEligibleScheduledReviewCard())
            {
                _companionDisplayStateMachine.TryShowInvitation();
            }

            return;
        }

        RefreshScheduledReviewInvitation();
        if (_companionDisplayStateMachine.IsInvitationDisplayed)
        {
            ShowReviewInvitationWindow();
            return;
        }

        PresentManualReview(companionClick: true);
    }

    private void CompanionWindow_HideRequested()
    {
        if (_companionDisplayStateMachine.IsHidden)
        {
            return;
        }

        _activePromptWindow?.CloseIfOpen();
        _companionDisplayStateMachine.TryHide();
        RefreshAssistantControls();
    }

    private void CompanionWindow_AssistantToggleRequested()
    {
        if (_assistantSession.IsActive)
        {
            UpdateAssistantState(isActive: false);
            return;
        }

        StartAssistant();
    }

    private void CompanionWindow_ShowApplicationRequested()
    {
        ShowMainWindow();
    }

    private void CompanionWindow_CompanionSettingsRequested()
    {
        ShowMainWindow();
        NavigateToSettings(SettingsSection.Companion);
    }

    private void ShowMainWindow()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        if (!IsVisible)
        {
            Show();
        }

        Activate();
    }

    private bool CanToggleCompanionVisibility =>
        !_isTeamsMeetingActive || !_companionDisplayStateMachine.IsHidden;

    private void RefreshCompanionVisibilityButton()
    {
        CompanionVisibilityButton.Content = Text(
            _companionDisplayStateMachine.IsHidden ? "ShowCompanion" : "HideCompanion");
        CompanionVisibilityButton.IsEnabled = CanToggleCompanionVisibility;
        RefreshTrayMenu();
    }

    private void RefreshCompanionWanderingMenu()
    {
        RefreshTrayMenu();
    }

    private void RefreshCompanionWanderingToggle()
    {
        if (CompanionWanderingToggle is null)
        {
            return;
        }

        var wasRefreshing = _isRefreshingPreferences;
        _isRefreshingPreferences = true;
        try
        {
            CompanionWanderingToggle.IsChecked = _companionWanderingEnabled;
        }
        finally
        {
            _isRefreshingPreferences = wasRefreshing;
        }
    }
}
