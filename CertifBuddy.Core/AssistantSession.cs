namespace CertifBuddy.Core;

public sealed class AssistantSession
{
    private readonly TimeProvider _timeProvider;
    private TimeSpan _interval;
    private DateTimeOffset _nextPresentationAt;
    private bool _hasStarted;
    private bool _isEnabled;
    private bool _isSuspended;
    private bool _isClosed;
    private bool _isPresentationInProgress;

    public AssistantSession(
        bool initiallyActive = false,
        TimeSpan? interval = null,
        TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _interval = interval ?? TimeSpan.FromMinutes(10);
        ValidateInterval(_interval);
        _isEnabled = initiallyActive;
        _hasStarted = initiallyActive;
        _nextPresentationAt = _timeProvider.GetUtcNow()
            + (initiallyActive ? _interval : TimeSpan.Zero);
    }

    public bool IsActive => _isEnabled && !_isSuspended && !_isClosed;

    public void Start()
    {
        if (_isClosed || _isEnabled)
        {
            return;
        }

        _isEnabled = true;
        _nextPresentationAt = _timeProvider.GetUtcNow()
            + (_hasStarted ? _interval : TimeSpan.Zero);
        _hasStarted = true;
    }

    public void Pause()
    {
        _isEnabled = false;
    }

    public bool CanPresent =>
        IsActive
        && !_isPresentationInProgress
        && _timeProvider.GetUtcNow() >= _nextPresentationAt;

    public bool TryBeginPresentation(bool hasEligibleCard)
    {
        if (!hasEligibleCard || !CanPresent)
        {
            return false;
        }

        _isPresentationInProgress = true;
        return true;
    }

    public void CompletePresentation()
    {
        if (!_isPresentationInProgress)
        {
            throw new InvalidOperationException(
                "Aucune sollicitation n’est en cours de présentation.");
        }

        _isPresentationInProgress = false;
        _hasStarted = true;
        _nextPresentationAt = _timeProvider.GetUtcNow() + _interval;
    }

    public void SetInterval(TimeSpan interval)
    {
        ValidateInterval(interval);
        if (_interval == interval)
        {
            return;
        }

        _interval = interval;
        if (_hasStarted)
        {
            _nextPresentationAt = _timeProvider.GetUtcNow() + _interval;
        }
    }

    public void Suspend()
    {
        _isSuspended = true;
    }

    public void Resume()
    {
        if (!_isSuspended)
        {
            return;
        }

        _isSuspended = false;
        if (_isEnabled && _hasStarted)
        {
            _nextPresentationAt = _timeProvider.GetUtcNow() + _interval;
        }
    }

    public void Close()
    {
        _isClosed = true;
        _isEnabled = false;
    }

    private static void ValidateInterval(TimeSpan interval)
    {
        if (interval < TimeSpan.FromMinutes(1)
            || interval > TimeSpan.FromMinutes(120))
        {
            throw new ArgumentOutOfRangeException(
                nameof(interval),
                "L’intervalle doit être compris entre 1 et 120 minutes.");
        }
    }
}
