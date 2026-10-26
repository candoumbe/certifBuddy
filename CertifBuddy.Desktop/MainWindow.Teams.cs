using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private readonly DispatcherTimer _teamsTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Func<bool> _detectTeamsMeeting;
    private bool _pauseDuringTeamsMeetings;
    private bool _isTeamsMeetingActive;
    private bool _isTeamsDetectionRunning;
    private bool _hasCheckedTeamsMeeting;

    private bool ShouldShowCompanion =>
        !_isTeamsMeetingActive && !_companionDisplayStateMachine.IsHidden;

    private async void TeamsTimer_Tick(object? sender, EventArgs e) =>
        await RefreshTeamsMeetingAsync();

    internal async Task RefreshTeamsMeetingAsync()
    {
        if (_isClosed || !_pauseDuringTeamsMeetings || _isTeamsDetectionRunning)
        {
            return;
        }

        _isTeamsDetectionRunning = true;
        try
        {
            var active = await Task.Run(_detectTeamsMeeting);
            if (!_isClosed && _pauseDuringTeamsMeetings)
            {
                TeamsDetectionStatus.Visibility = Visibility.Collapsed;
                TeamsDetectionStatus.ToolTip = null;
                ApplyTeamsMeetingState(active);
            }
        }
        catch (Exception exception) when (exception is COMException or ElementNotAvailableException
            or InvalidOperationException or Win32Exception or UnauthorizedAccessException)
        {
            if (!_isClosed && _pauseDuringTeamsMeetings)
            {
                TeamsDetectionStatus.Visibility = Visibility.Visible;
                TeamsDetectionStatus.ToolTip = exception.Message;
            }
        }
        finally
        {
            _hasCheckedTeamsMeeting = true;
            _isTeamsDetectionRunning = false;
            if (!_isClosed)
            {
                RefreshAssistantControls();
            }
        }
    }

    private void ApplyTeamsMeetingState(bool isActive)
    {
        isActive &= _pauseDuringTeamsMeetings;
        if (_isTeamsMeetingActive == isActive)
        {
            return;
        }

        _isTeamsMeetingActive = isActive;
        UpdateSystemAvailability();
        DismissScheduledReviewInvitation();
        _companionWindow.SetCompanionVisible(ShouldShowCompanion);
    }
}
