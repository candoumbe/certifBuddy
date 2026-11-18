using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class MainWindow
{
    private CompanionTrayIcon? _trayIcon;
    private string? _nextQuestionCountdown;
    private bool _hasShownBackgroundNotice;

    internal CompanionTrayIcon? TrayIcon => _trayIcon;

    private void InitializeTrayIcon()
    {
        _trayIcon = new CompanionTrayIcon(UiText.Get("ApplicationTitle", _uiLanguage));
        _trayIcon.MenuOpening += RefreshTrayMenu;
        _trayIcon.CompanionVisibilityToggleRequested += ToggleCompanionVisibility;
        _trayIcon.AssistantToggleRequested += CompanionWindow_AssistantToggleRequested;
        _trayIcon.ShowApplicationRequested += CompanionWindow_ShowApplicationRequested;
        _trayIcon.CompanionSettingsRequested += CompanionWindow_CompanionSettingsRequested;
        _trayIcon.WanderingToggleRequested += ToggleCompanionWandering;
        _trayIcon.ExitRequested += ExitApplication;
        RefreshTrayMenu();
    }

    private void DisposeTrayIcon()
    {
        var trayIcon = _trayIcon;
        _trayIcon = null;
        trayIcon?.Dispose();
    }

    private void HideToTray()
    {
        CloseBubblePreview();
        Hide();
        if (_hasShownBackgroundNotice)
        {
            return;
        }

        _hasShownBackgroundNotice = true;
        _trayIcon?.ShowNotice(Text("ApplicationTitle"), Text("RunningInBackground"));
    }

    private void RefreshTrayMenu()
    {
        var state = new CompanionMenuState(
            _nextQuestionCountdown,
            Text(_companionDisplayStateMachine.IsHidden ? "ShowCompanion" : "HideCompanion"),
            CanToggleCompanionVisibility,
            Text(_assistantSession.IsActive ? "PauseAssistant" : "ResumeAssistant"),
            Text("ShowApplication"),
            Text("CompanionSettingsShortcut"),
            Text(_companionWanderingEnabled ? "DisableCompanionWandering" : "EnableCompanionWandering"),
            Text("ExitApplication"));
        _trayIcon?.Update(state);
        _companionWindow.UpdateContextMenu(state);
    }
}
