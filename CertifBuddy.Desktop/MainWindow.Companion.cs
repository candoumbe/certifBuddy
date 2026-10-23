using System.Windows;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private bool _companionWanderingEnabled;

    private void CompanionVisibility_Click(object sender, RoutedEventArgs e)
    {
        if (_companionDisplayStateMachine.IsQuestionDisplayed)
        {
            return;
        }

        if (_companionDisplayStateMachine.IsHidden)
        {
            _companionDisplayStateMachine.Show();
        }
        else
        {
            _companionDisplayStateMachine.TryHide();
        }
    }

    private void CompanionWandering_Click(object sender, RoutedEventArgs e)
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
        _companionWindow.SetCompanionVisible(!_companionDisplayStateMachine.IsHidden);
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
        _reviewInvitationWindow?.PlaceNextTo(_companionWindow.Bounds, _companionWindow.WorkArea);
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

    private void RefreshCompanionVisibilityButton()
    {
        CompanionVisibilityButton.Content = Text(
            _companionDisplayStateMachine.IsHidden ? "ShowCompanion" : "HideCompanion");
        CompanionVisibilityButton.IsEnabled = !_companionDisplayStateMachine.IsQuestionDisplayed;
    }

    private void RefreshCompanionWanderingButton() =>
        CompanionWanderingButton.Content = Text(
            _companionWanderingEnabled ? "DisableCompanionWandering" : "EnableCompanionWandering");
}
