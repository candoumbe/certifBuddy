using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CertifBuddy.Core;
using Microsoft.Win32;

namespace CertifBuddy.Desktop;

/// <summary>
/// Transparent, borderless and non-activating overlay hosting the pixel-art companion.
/// </summary>
public partial class CompanionWindow : Window
{
    private static readonly NormalizedPosition DefaultPosition = new(0.95, 0.9);

    private readonly CompanionWanderer _wanderer = new(new Random());
    private readonly CompanionAnimationStateMachine _animationStateMachine = new();
    private readonly DispatcherTimer _motionTimer = new(DispatcherPriority.Render)
    {
        Interval = TimeSpan.FromMilliseconds(40)
    };
    private readonly CompanionPointerGesture _pointerGesture = new();
    private readonly string? _savedMonitorDeviceId;
    private readonly NormalizedPosition? _savedPosition;
    private HwndSource? _source;
    private MonitorWorkArea? _currentMonitor;
    private DateTimeOffset _lastMotionTick;
    private bool _isAssistantActive;
    private bool _isWanderingEnabled = true;
    private bool _isQuestionDisplayed;
    private bool _isPointerPressed;
    private bool _isDragging;
    private bool _isClosed;
    private bool _isShutdownRequested;

    public CompanionWindow(string? savedMonitorDeviceId, double? savedPositionX, double? savedPositionY)
    {
        _savedMonitorDeviceId = savedMonitorDeviceId;
        _savedPosition = savedPositionX is { } x && savedPositionY is { } y
            ? new NormalizedPosition(x, y)
            : null;
        InitializeComponent();
        _motionTimer.Tick += MotionTimer_Tick;
        _animationStateMachine.AnimationRequested += CompanionAnimationStateMachine_AnimationRequested;
        _animationStateMachine.CompanionHidden += CompanionAnimationStateMachine_CompanionHidden;
        Character.AnimationCompleted += _animationStateMachine.AnimationCompleted;
        IsVisibleChanged += (_, _) => UpdateMotion();
        SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
    }

    /// <summary>Raised after the user dropped the companion at a new position.</summary>
    public event Action<string, NormalizedPosition>? PositionCommitted;

    /// <summary>Raised whenever the companion moved, so that an open bubble can follow it.</summary>
    public event Action? BoundsChanged;

    /// <summary>Raised when the user clicks the companion without starting a drag.</summary>
    public event Action? ClickRequested;

    public event Action? HideRequested;

    public event Action? AssistantToggleRequested;

    public event Action? ShowApplicationRequested;

    public event Action? CompanionSettingsRequested;

    public event Action? ExitRequested;

    /// <summary>Raised when the user asks, from the context menu, to start or stop walking.</summary>
    public event Action? WanderingToggleRequested;

    public PixelArtCharacterControl CharacterControl => Character;

    /// <summary>Gets the companion bounds in device-independent screen units.</summary>
    public ScreenRect Bounds => new(Left, Top, CompanionSize.Width, CompanionSize.Height);

    /// <summary>Gets the work area of the monitor where the companion currently is.</summary>
    public ScreenRect WorkArea => CurrentMonitor.WorkArea;

    public bool IsAssistantActive
    {
        get => _isAssistantActive;
        set
        {
            _isAssistantActive = value;
            _animationStateMachine.SetPaused(!value);
            UpdateMotion();
        }
    }

    public bool IsContinuousReviewActive
    {
        set => _animationStateMachine.SetContinuousReviewActive(value);
    }

    public bool IsQuestionDisplayed
    {
        get => _isQuestionDisplayed;
        set
        {
            _isQuestionDisplayed = value;
            _animationStateMachine.SetQuestionDisplayed(value);
            UpdateMotion();
        }
    }

    public bool IsWanderingEnabled
    {
        get => _isWanderingEnabled;
        set
        {
            _isWanderingEnabled = value;
            UpdateMotion();
        }
    }

    public bool IsInvitationDisplayed
    {
        set => _animationStateMachine.SetInvitationDisplayed(value);
    }

    public void SetCompanionVisible(bool isVisible)
    {
        if (_isClosed)
        {
            return;
        }

        if (isVisible && !IsVisible)
        {
            Show();
        }

        if (isVisible)
        {
            _animationStateMachine.SetVisible(true);
        }
        else if (IsVisible)
        {
            _animationStateMachine.SetVisible(false);
        }

        UpdateMotion();
    }

    public void SetCharacterState(CompanionCharacterState state)
    {
        Character.UpdateStateWithoutPlayback(state);
        _animationStateMachine.SetReviewState(state);
    }

    public void SetNextQuestionCountdown(string? text)
    {
        NextQuestionCountdown.Header = text ?? string.Empty;
        NextQuestionCountdown.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    internal void UpdateContextMenu(CompanionMenuState state)
    {
        SetNextQuestionCountdown(state.NextQuestionCountdown);
        HideCompanionMenuItem.Header = state.CompanionVisibilityText;
        HideCompanionMenuItem.IsEnabled = state.CanToggleCompanionVisibility;
        AssistantMenuItem.Header = state.AssistantText;
        ShowApplicationMenuItem.Header = state.ShowApplicationText;
        CompanionSettingsMenuItem.Header = state.CompanionSettingsText;
        CompanionWanderingMenuItem.Header = state.WanderingText;
        ExitApplicationMenuItem.Header = state.ExitText;
    }

    /// <summary>Gets whether the companion is currently moving on its own.</summary>
    public bool IsWandering => _motionTimer.IsEnabled;

    private ScreenSize CompanionSize => new(Width, Height);

    internal void SetSizePercent(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(percent, AppSettings.MinimumDisplaySizePercent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, AppSettings.MaximumDisplaySizePercent);
        var size = 128d * percent / 100;
        Width = size;
        Height = size;
        Character.Width = size;
        Character.Height = size;
        _wanderer.Reset();
        if (_source is not null)
        {
            MoveTo(CompanionLayout.ClampToWorkArea(WorkArea, CompanionSize, Bounds.TopLeft));
            BoundsChanged?.Invoke();
        }
    }

    private MonitorWorkArea CurrentMonitor => _currentMonitor ??= FindMonitorOfCompanion();

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        _source = NonActivatingWindow.Apply(this);
        _source.AddHook(ConstrainMoveHook);
        RestorePosition();
    }

    private void RestorePosition()
    {
        var monitors = ScreenMonitors.GetAll(this);
        var monitor = monitors.FirstOrDefault(
                candidate => string.Equals(candidate.DeviceId, _savedMonitorDeviceId, StringComparison.Ordinal))
            ?? monitors.FirstOrDefault(candidate => candidate.IsPrimary)
            ?? ScreenMonitors.FromPoint(this, new ScreenPoint(0, 0));
        var topLeft = CompanionLayout.Denormalize(
            monitor.WorkArea,
            CompanionSize,
            SanitizeNormalizedPosition(_savedPosition) ?? DefaultPosition);
        _currentMonitor = monitor;
        MoveTo(topLeft);
    }

    private static NormalizedPosition? SanitizeNormalizedPosition(NormalizedPosition? position) =>
        position is { } value && double.IsFinite(value.X) && double.IsFinite(value.Y)
            ? value
            : null;

    private void CompanionSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isClosed
            || e.ButtonState != MouseButtonState.Pressed
            || !CompanionSurface.CaptureMouse())
        {
            return;
        }

        var position = e.GetPosition(CompanionSurface);
        _pointerGesture.Begin(new ScreenPoint(position.X, position.Y));
        _isPointerPressed = true;
        e.Handled = true;
        UpdateMotion();
    }

    private void CompanionSurface_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isPointerPressed
            || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(CompanionSurface);
        if (!_pointerGesture.TryStartDrag(
                new ScreenPoint(position.X, position.Y),
                SystemParameters.MinimumHorizontalDragDistance,
                SystemParameters.MinimumVerticalDragDistance))
        {
            return;
        }

        e.Handled = true;
        _isDragging = true;
        CompanionSurface.ReleaseMouseCapture();
        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            _pointerGesture.Complete();
            _isPointerPressed = false;
            _isDragging = false;
            try
            {
                CommitPosition();
            }
            finally
            {
                UpdateMotion();
            }
        }
    }

    private void CompanionSurface_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // Foreground ownership lets Windows dismiss the menu when the user clicks another app.
        if (_source is not null)
        {
            // Windows can deny foreground activation; the menu can still open.
            _ = NativeMethods.SetForegroundWindow(_source.Handle);
        }

        AssistantMenuItem.Header = FindResource(
            _isAssistantActive ? "PauseAssistant" : "ResumeAssistant");
        CompanionWanderingMenuItem.Header = FindResource(
            _isWanderingEnabled ? "DisableCompanionWandering" : "EnableCompanionWandering");
    }

    private void HideCompanionMenuItem_Click(object sender, RoutedEventArgs e) =>
        HideRequested?.Invoke();

    private void AssistantMenuItem_Click(object sender, RoutedEventArgs e) =>
        AssistantToggleRequested?.Invoke();

    private void ShowApplicationMenuItem_Click(object sender, RoutedEventArgs e) =>
        ShowApplicationRequested?.Invoke();

    private void CompanionSettingsMenuItem_Click(object sender, RoutedEventArgs e) =>
        CompanionSettingsRequested?.Invoke();

    private void ExitApplicationMenuItem_Click(object sender, RoutedEventArgs e) =>
        ExitRequested?.Invoke();

    private void CompanionWanderingMenuItem_Click(object sender, RoutedEventArgs e) =>
        WanderingToggleRequested?.Invoke();

    private void CompanionSurface_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isPointerPressed)
        {
            return;
        }

        var wasClick = _pointerGesture.Complete();
        _isPointerPressed = false;
        CompanionSurface.ReleaseMouseCapture();
        UpdateMotion();
        e.Handled = true;
        if (wasClick)
        {
            ClickRequested?.Invoke();
        }
    }

    private void CompanionSurface_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_isPointerPressed || _isDragging)
        {
            return;
        }

        _pointerGesture.Complete();
        _isPointerPressed = false;
        UpdateMotion();
    }

    private void CommitPosition()
    {
        if (_isClosed)
        {
            return;
        }

        _wanderer.Reset();
        _currentMonitor = FindMonitorOfCompanion();
        MoveTo(CompanionLayout.ClampToWorkArea(WorkArea, CompanionSize, Bounds.TopLeft));
        if (!string.IsNullOrEmpty(_currentMonitor.DeviceId))
        {
            PositionCommitted?.Invoke(
                _currentMonitor.DeviceId,
                CompanionLayout.Normalize(WorkArea, CompanionSize, Bounds.TopLeft));
        }
    }

    private void UpdateMotion()
    {
        var canWander = !_isClosed
            && IsVisible
            && CompanionMotionPolicy.CanWander(
                _isAssistantActive,
                _isQuestionDisplayed,
                _isPointerPressed || _isDragging,
                _isWanderingEnabled);
        if (canWander == _motionTimer.IsEnabled)
        {
            return;
        }

        if (canWander)
        {
            _lastMotionTick = DateTimeOffset.UtcNow;
            _motionTimer.Start();
        }
        else
        {
            _motionTimer.Stop();
            _wanderer.Reset();
            _animationStateMachine.SetMoving(false);
        }
    }

    private void MotionTimer_Tick(object? sender, EventArgs e)
    {
        var now = DateTimeOffset.UtcNow;
        var elapsed = now - _lastMotionTick;
        _lastMotionTick = now;
        var currentPosition = Bounds.TopLeft;
        var nextPosition = _wanderer.Advance(currentPosition, WorkArea, CompanionSize, elapsed);
        Character.UpdateMovementDirection(currentPosition.X, nextPosition.X);
        _animationStateMachine.SetMoving(nextPosition != currentPosition);
        MoveTo(nextPosition);
    }

    private void CompanionAnimationStateMachine_AnimationRequested(string animationId)
    {
        Character.Play(animationId);
        if (Character.Preset is null)
        {
            _animationStateMachine.AnimationCompleted(animationId);
        }
    }

    private void CompanionAnimationStateMachine_CompanionHidden()
    {
        if (!_isClosed && IsVisible)
        {
            Hide();
        }
    }

    private void MoveTo(ScreenPoint topLeft)
    {
        Left = topLeft.X;
        Top = topLeft.Y;
    }

    private MonitorWorkArea FindMonitorOfCompanion() =>
        ScreenMonitors.FromPoint(
            this,
            new ScreenPoint(Left + CompanionSize.Width / 2, Top + CompanionSize.Height / 2));

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        _currentMonitor = FindMonitorOfCompanion();
        BoundsChanged?.Invoke();
    }

    private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_isClosed)
            {
                return;
            }

            _wanderer.Reset();
            _currentMonitor = FindMonitorOfCompanion();
            MoveTo(CompanionLayout.ClampToWorkArea(WorkArea, CompanionSize, Bounds.TopLeft));
        });
    }

    /// <summary>Closes the companion together with the application.</summary>
    public void CloseForShutdown()
    {
        _isShutdownRequested = true;
        Close();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // The companion lives as long as the application: an external WM_CLOSE must not orphan it.
        e.Cancel = !_isShutdownRequested;
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _isClosed = true;
        _motionTimer.Stop();
        Character.IsPaused = true;
        Character.AnimationCompleted -= _animationStateMachine.AnimationCompleted;
        _animationStateMachine.AnimationRequested -= CompanionAnimationStateMachine_AnimationRequested;
        _animationStateMachine.CompanionHidden -= CompanionAnimationStateMachine_CompanionHidden;
        SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
        _source?.RemoveHook(ConstrainMoveHook);
    }

    /// <summary>Dismisses the menu on app deactivation and constrains the window while dragging.</summary>
    private IntPtr ConstrainMoveHook(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WM_ACTIVATEAPP && wParam == IntPtr.Zero)
        {
            CompanionContextMenu.IsOpen = false;
        }

        if (message != NativeMethods.WM_MOVING || lParam == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        if (ScreenMonitors.GetDeviceWorkAreaUnderCursor() is not { } workArea)
        {
            return IntPtr.Zero;
        }

        var rect = Marshal.PtrToStructure<NativeMethods.RECT>(lParam);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var left = Math.Clamp(rect.Left, workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
        var top = Math.Clamp(rect.Top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));
        rect.Left = left;
        rect.Top = top;
        rect.Right = left + width;
        rect.Bottom = top + height;
        Marshal.StructureToPtr(rect, lParam, fDeleteOld: false);
        handled = true;
        return new IntPtr(1);
    }
}
