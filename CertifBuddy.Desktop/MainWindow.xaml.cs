using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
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
    private readonly StartupRegistration? _startupRegistration;
    private readonly Func<Task> _checkForUpdates;
    private bool _isClosed;
    private bool _isCompanionStarted;
    private bool _keepCompanionVisibleAfterSeries;
    private ManualReviewMode _clickReviewMode;
    private string _uiLanguage;

    internal MainWindow(AssistantSession assistantSession, LocalStore localStore, StartupRegistration startupRegistration)
        : this(
            assistantSession,
            localStore,
            new TeamsMeetingDetector().IsMeetingActive,
            startupRegistration,
            createTrayIcon: true)
    {
    }

    /// <param name="startupRegistration">Windows startup entry; <see langword="null"/> leaves the registry untouched.</param>
    /// <param name="createTrayIcon">Whether to add the notification area icon.</param>
    /// <param name="openExternalLink">Optional browser launcher for external navigation.</param>
    internal MainWindow(
        AssistantSession assistantSession,
        LocalStore localStore,
        Func<bool> detectTeamsMeeting,
        StartupRegistration? startupRegistration = null,
        bool createTrayIcon = false,
        Action<Uri>? openExternalLink = null,
        Func<Task>? checkForUpdates = null)
    {
        _openExternalLink = openExternalLink ?? ExternalBrowser.Open;
        _checkForUpdates = checkForUpdates ?? (() => ((App)Application.Current).CheckForUpdatesAsync(userInitiated: true));
        _detectTeamsMeeting = detectTeamsMeeting ?? throw new ArgumentNullException(nameof(detectTeamsMeeting));
        _assistantSession = assistantSession ?? throw new ArgumentNullException(nameof(assistantSession));
        _localStore = localStore ?? throw new ArgumentNullException(nameof(localStore));
        _startupRegistration = startupRegistration;
        var settings = _localStore.GetSettings();
        _activeAvatarPresetId = settings.AvatarPresetId;
        _uiLanguage = settings.UiLanguage;
        _reviewSnoozeMinutes = settings.ReviewSnoozeMinutes;
        _companionWanderingEnabled = settings.CompanionWanderingEnabled;
        _pauseDuringTeamsMeetings = settings.PauseDuringTeamsMeetings;
        _keepCompanionVisibleAfterSeries = !settings.AutoHideCompanionAfterSeries;
        _clickReviewMode = settings.ClickReviewMode;
        UiResources.SetLanguage(_uiLanguage);
        InitializeComponent();
        ApplicationVersionText.Text = UpdateClient.GetApplicationVersion();
        SetInitialWindowBounds(SystemParameters.WorkArea);
        InitializeStatisticsFilters();
        UpdateNavigation(_currentPage);
        _companionWindow = new CompanionWindow(
            settings.MonitorDeviceId,
            settings.PositionX,
            settings.PositionY);
        _companionWindow.IsWanderingEnabled = _companionWanderingEnabled;
        InitializeAvatarSizes(settings);
        _companionDisplayStateMachine.SetPaused(!_assistantSession.IsActive);
        _companionWindow.PositionCommitted += CompanionWindow_PositionCommitted;
        _companionWindow.BoundsChanged += CompanionWindow_BoundsChanged;
        _companionWindow.ClickRequested += CompanionWindow_ClickRequested;
        _companionWindow.HideRequested += CompanionWindow_HideRequested;
        _companionWindow.AssistantToggleRequested += CompanionWindow_AssistantToggleRequested;
        _companionWindow.ShowApplicationRequested += CompanionWindow_ShowApplicationRequested;
        _companionWindow.CompanionSettingsRequested += CompanionWindow_CompanionSettingsRequested;
        _companionWindow.ExitRequested += ExitApplication;
        _companionWindow.WanderingToggleRequested += CompanionWindow_WanderingToggleRequested;
        _characterStateMachine.StateChanged += _companionWindow.SetCharacterState;
        _avatarLoadError = LoadCompanionAvatar(_activeAvatarPresetId);
        UiResources.SetAvatarPreset(_avatarLoadError is null ? _activeAvatarPresetId : null);
        InitializeAvatarPresetOptions();
        if (createTrayIcon)
        {
            InitializeTrayIcon();
        }

        _companionDisplayStateMachine.StateChanged += CompanionDisplayStateMachine_StateChanged;
        ContentRendered += MainWindow_ContentRendered;
        _reviewTimer.Tick += ReviewTimer_Tick;
        _teamsTimer.Tick += TeamsTimer_Tick;
        SystemEvents.SessionSwitch += SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged += SystemEvents_PowerModeChanged;
        MagellanTheme.Changed += MagellanTheme_Changed;
        RefreshAssistantControls();
        RefreshAssistantPreferences();
        RefreshPackageList();
        _reviewTimer.Start();
        _teamsTimer.Start();
    }

    internal void SetInitialWindowBounds(Rect workArea)
    {
        var width = Math.Min(1000, workArea.Width * 0.9);
        var height = Math.Min(760, workArea.Height * 0.9);
        MinWidth = Math.Min(900, width);
        MinHeight = Math.Min(600, height);
        Width = width;
        Height = height;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = workArea.Left + (workArea.Width - width) / 2;
        Top = workArea.Top + (workArea.Height - height) / 2;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _isClosed = true;
        _reviewTimer.Stop();
        _teamsTimer.Stop();
        SystemEvents.SessionSwitch -= SystemEvents_SessionSwitch;
        SystemEvents.PowerModeChanged -= SystemEvents_PowerModeChanged;
        MagellanTheme.Changed -= MagellanTheme_Changed;
        _assistantSession.Close();
        _presentedCardIds.Clear();
        _activePromptWindow?.CloseIfOpen();
        CloseBubblePreview();
        DismissScheduledReviewInvitation();
        _companionWindow.CloseForShutdown();
        DisposeTrayIcon();
    }

    /// <summary>Starts the companion and the assistant without showing the main window.</summary>
    internal async void StartInBackground() => await StartCompanionAsync();

    /// <summary>Closes the main window, the companion and the notification icon, ending the application.</summary>
    internal void ExitApplication() => Close();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
        source?.AddHook(CloseToTrayHook);
        if (source?.CompositionTarget is { } target
            && ScreenMonitors.GetDeviceWorkAreaUnderCursor() is { } area)
        {
            SetInitialWindowBounds(Rect.Transform(
                new Rect(area.Left, area.Top, area.Right - area.Left, area.Bottom - area.Top),
                target.TransformFromDevice));
        }
    }

    // The title-bar close button, Alt+F4 and the taskbar "Close window" command all go through
    // SC_CLOSE: they only hide the window so that the companion keeps running. A programmatic Close()
    // (Exit command, session end) does not, and still shuts the application down.
    private IntPtr CloseToTrayHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == NativeMethods.WM_SYSCOMMAND
            && (wParam.ToInt64() & 0xFFF0) == NativeMethods.SC_CLOSE
            && _trayIcon is not null
            && !_isClosed)
        {
            handled = true;
            HideToTray();
        }

        return IntPtr.Zero;
    }

    private async void MainWindow_ContentRendered(object? sender, EventArgs e)
    {
        ContentRendered -= MainWindow_ContentRendered;
        await StartCompanionAsync();
    }

    private async Task StartCompanionAsync()
    {
        if (_isCompanionStarted)
        {
            return;
        }

        _isCompanionStarted = true;
        await RefreshTeamsMeetingAsync();
        if (!_isClosed)
        {
            _companionWindow.SetCompanionVisible(ShouldShowCompanion);
        }

        if (_avatarLoadError is { } diagnostic)
        {
            var message = $"{Text("AvatarLoadFailure")}{Environment.NewLine}{UiText.Format("StorageDiagnostic", _uiLanguage, diagnostic)}";
            if (IsVisible)
            {
                MessageBox.Show(this, message, Text("ApplicationTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                MessageBox.Show(message, Text("ApplicationTitle"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private string Text(string key) => UiText.Get(key, _uiLanguage, UiResources.CurrentAvatarPresetId);
}
