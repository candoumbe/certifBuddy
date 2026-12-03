using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

/// <summary>
/// Plays the sequences of a loaded avatar preset in the companion overlay. A single timer is scheduled from a
/// monotonic clock to the next frame boundary; it never runs while the control is unloaded, hidden or paused,
/// nor after a non-looping sequence has ended.
/// </summary>
public partial class PixelArtCharacterControl : UserControl
{
    private static readonly long ClockOrigin = Stopwatch.GetTimestamp();

    private readonly DispatcherTimer _frameTimer = new(DispatcherPriority.Render);
    private LoadedAvatarPreset? _preset;
    private AvatarSequence? _sequence;
    private CompanionCharacterState _state = CompanionCharacterState.Idle;
    private TimeSpan _elapsedBeforeRun;
    private TimeSpan? _runStartedAt;
    private bool _isPaused;
    private bool _isLoaded;
    private bool _isCompleted;
    private bool _isMovingLeft;

    public PixelArtCharacterControl()
    {
        InitializeComponent();
        _frameTimer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => SetLoaded(true);
        Unloaded += (_, _) => SetLoaded(false);
        IsVisibleChanged += (_, _) => UpdateRunState();
    }

    /// <summary>Raised when a non-looping sequence reaches its last frame.</summary>
    public event Action<string>? AnimationCompleted;

    /// <summary>Gets or sets the preset whose sequences are displayed; changing it restarts the current animation.</summary>
    public LoadedAvatarPreset? Preset
    {
        get => _preset;
        set
        {
            _preset = value;
            AutomationProperties.SetHelpText(this, string.Empty);
            Play(AnimationId);
        }
    }

    /// <summary>Gets or sets the expression requested by the review state machine.</summary>
    public CompanionCharacterState State
    {
        get => _state;
        set
        {
            if (_state == value)
            {
                return;
            }

            _state = value;
            Play(AvatarStoryboard.AnimationFor(value));
        }
    }

    internal void UpdateStateWithoutPlayback(CompanionCharacterState state) => _state = state;

    internal void UpdateMovementDirection(double currentX, double nextX)
    {
        if (nextX < currentX)
        {
            _isMovingLeft = true;
        }
        else if (nextX > currentX)
        {
            _isMovingLeft = false;
        }

        UpdateDirectionTransform();
    }

    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (_isPaused == value)
            {
                return;
            }

            _isPaused = value;
            UpdateRunState();
        }
    }

    public string AnimationId { get; private set; } = AvatarStoryboard.Idle;

    /// <summary>Gets the displayed frame index, or -1 when no preset is displayed.</summary>
    public int FrameIndex { get; private set; } = -1;

    public bool IsAnimationTimerRunning => _frameTimer.IsEnabled;

    /// <summary>Monotonic clock; replaced by tests to control time.</summary>
    internal Func<TimeSpan> Clock { get; set; } = static () => Stopwatch.GetElapsedTime(ClockOrigin);

    private TimeSpan Elapsed => _elapsedBeforeRun + (_runStartedAt is { } start ? Clock() - start : TimeSpan.Zero);

    private bool CanRun => _isLoaded && IsVisible && !_isPaused && _sequence is not null && !_isCompleted;

    /// <summary>Replaces the current sequence and plays the new one from its first frame.</summary>
    /// <exception cref="AvatarAssetException">The loaded preset has no such animation.</exception>
    public void Play(string animationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(animationId);
        var sequence = _preset?.GetSequence(animationId);
        AnimationId = animationId;
        _sequence = sequence;
        UpdateDirectionTransform();
        _isCompleted = false;
        _elapsedBeforeRun = TimeSpan.Zero;
        _runStartedAt = CanRun ? Clock() : null;
        Refresh();
    }

    private void UpdateDirectionTransform() =>
        CharacterDirection.ScaleX = _preset?.MirrorMoveWhenGoingLeft == true
            && AnimationId == AvatarStoryboard.Move && _isMovingLeft ? -1 : 1;

    /// <summary>Removes the preset and exposes the load diagnostic instead of a fallback sprite.</summary>
    public void ShowLoadError(string diagnostic)
    {
        Preset = null;
        AutomationProperties.SetHelpText(this, diagnostic);
    }

    /// <summary>Recomputes the displayed frame; called by the timer and by tests driving <see cref="Clock"/>.</summary>
    internal void Refresh()
    {
        _frameTimer.Stop();
        if (_sequence is null)
        {
            CharacterImage.Source = null;
            FrameIndex = -1;
            return;
        }

        var position = _sequence.Timeline.GetPosition(Elapsed);
        FrameIndex = position.FrameIndex;
        CharacterImage.Source = _sequence.Frames[position.FrameIndex];
        if (position.IsCompleted)
        {
            Complete();
            return;
        }

        if (_runStartedAt is not null && position.UntilNextFrame is { } untilNextFrame)
        {
            _frameTimer.Interval = untilNextFrame < TimeSpan.FromMilliseconds(1) ? TimeSpan.FromMilliseconds(1) : untilNextFrame;
            _frameTimer.Start();
        }
    }

    private void Complete()
    {
        _elapsedBeforeRun = Elapsed;
        _runStartedAt = null;
        _isCompleted = true;
        var completedId = AnimationId;
        AnimationCompleted?.Invoke(completedId);

        // Preserve standalone control behavior when no coordinator replaces the completed sequence.
        if (_isCompleted && AnimationId == completedId && completedId != AvatarStoryboard.Disappear)
        {
            Play(AvatarStoryboard.Idle);
        }
    }

    private void SetLoaded(bool isLoaded)
    {
        _isLoaded = isLoaded;
        UpdateRunState();
    }

    private void UpdateRunState()
    {
        if (CanRun)
        {
            _runStartedAt ??= Clock();
        }
        else if (_runStartedAt is not null)
        {
            _elapsedBeforeRun = Elapsed;
            _runStartedAt = null;
        }

        Refresh();
    }
}
