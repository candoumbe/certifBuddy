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

    private void CompanionWandering_Click(object sender, RoutedEventArgs e) =>
        ToggleCompanionWandering();

    private void CompanionWindow_WanderingToggleRequested() => ToggleCompanionWandering();

    private void ToggleCompanionWandering()
    {
        var enabled = !_companionWanderingEnabled;
        try
        {
            var settings = _localStore.GetSettings();
            _localStore.SaveSettings(settings with { CompanionWanderingEnabled = enabled });
            _companionWanderingEnabled = enabled;
            _companionWindow.IsWanderingEnabled = enabled;
            RefreshCompanionWanderingButton();
        }
        catch (LocalStorageException exception)
        {
            ShowSettingsStorageError(exception);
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
        _activePromptWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
        _bubblePreviewWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
    }

    private void CompanionWindow_ClickRequested()
    {
        if (_companionDisplayStateMachine.State is CompanionDisplayState.Invitation
            or CompanionDisplayState.Question)
        {
            return;
        }

        PresentNextReviewCard(manual: true);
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

    private void RefreshCompanionWanderingButton()
    {
        CompanionWanderingButton.Content = Text(
            _companionWanderingEnabled ? "DisableCompanionWandering" : "EnableCompanionWandering");
        RefreshTrayMenu();
    }
}
