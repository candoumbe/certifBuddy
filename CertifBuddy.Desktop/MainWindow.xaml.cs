using System.ComponentModel;
using System.Windows;
using Microsoft.Win32;
using CertifBuddy.Core;
using CertifBuddy.Infrastructure;

namespace CertifBuddy.Desktop;

public partial class MainWindow : Window
{
    private readonly AssistantSession _assistantSession;
    private readonly LocalStore _localStore;
    private readonly CompanionCharacterStateMachine _characterStateMachine = new();
    private readonly CompanionDisplayStateMachine _companionDisplayStateMachine = new();
    private readonly CompanionWindow _companionWindow;
    private bool _isClosed;
    private string _uiLanguage;

    public MainWindow(AssistantSession assistantSession, LocalStore localStore)
        : this(assistantSession, localStore, new TeamsMeetingDetector().IsMeetingActive)
    {
    }

    internal MainWindow(
        AssistantSession assistantSession,
        LocalStore localStore,
        Func<bool> detectTeamsMeeting)
    {
        _detectTeamsMeeting = detectTeamsMeeting ?? throw new ArgumentNullException(nameof(detectTeamsMeeting));
        _assistantSession = assistantSession ?? throw new ArgumentNullException(nameof(assistantSession));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        var settings = _localStore.GetSettings();
        _activeAvatarPresetId = settings.AvatarPresetId;
        _pendingAvatarPresetId = settings.AvatarPresetId;
        _uiLanguage = settings.UiLanguage;
        _reviewSnoozeMinutes = settings.ReviewSnoozeMinutes;
        _companionWanderingEnabled = settings.CompanionWanderingEnabled;
        _pauseDuringTeamsMeetings = settings.PauseDuringTeamsMeetings;
        UiResources.SetLanguage(_uiLanguage);
        InitializeComponent();
        InitializeStatisticsFilters();
        UpdateNavigation(_currentPage);
        _companionWindow = new CompanionWindow(
            settings.MonitorDeviceId,
            settings.PositionX,
            settings.PositionY);
        _companionWindow.IsWanderingEnabled = _companionWanderingEnabled;
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        _companionWindow.PositionCommitted += CompanionWindow_PositionCommitted;
        _companionWindow.BoundsChanged += CompanionWindow_BoundsChanged;
        _companionWindow.ClickRequested += CompanionWindow_ClickRequested;
        _companionWindow.HideRequested += CompanionWindow_HideRequested;
        _companionWindow.AssistantToggleRequested += CompanionWindow_AssistantToggleRequested;
        _companionWindow.ShowApplicationRequested += CompanionWindow_ShowApplicationRequested;
        _characterStateMachine.StateChanged += _companionWindow.SetCharacterState;
        _avatarLoadError = LoadCompanionAvatar(_activeAvatarPresetId);
        InitializeAvatarPresetOptions();
        _companionDisplayStateMachine.StateChanged += CompanionDisplayStateMachine_StateChanged;
        ContentRendered += MainWindow_ContentRendered;
        _reviewTimer.Tick += ReviewTimer_Tick;
        _teamsTimer.Tick += TeamsTimer_Tick;
        SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        RefreshAssistantControls();
        RefreshAssistantPreferences();
        RefreshPackageList();
        _reviewTimer.Start();
        _teamsTimer.Start();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _isClosed = true;
        _reviewTimer.Stop();
        _teamsTimer.Stop();
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        _assistantSession.Close();
        _presentedCardIds.Clear();
        _activePromptWindow?.CloseIfOpen();
        DismissScheduledReviewInvitation();
        _companionWindow.CloseForShutdown();
    }

    private async void MainWindow_ContentRendered(object? sender, EventArgs e)
    {
        ContentRendered -= MainWindow_ContentRendered;
        await RefreshTeamsMeetingAsync();
        if (!_isClosed)
        {
            _companionWindow.SetCompanionVisible(ShouldShowCompanion);
        }

        if (_avatarLoadError is { } diagnostic)
        {
            MessageBox.Show(
                this,
                $"{Text("AvatarLoadFailure")}{Environment.NewLine}{UiText.Format("StorageDiagnostic", _uiLanguage, diagnostic)}",
                Text("ApplicationTitle"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private string Text(string key) => UiText.Get(key, _uiLanguage);
}
