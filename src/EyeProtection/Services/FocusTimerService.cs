using System;
using Avalonia.Threading;

namespace EyeProtection.Services;

public sealed class LockStartedEventArgs : EventArgs
{
    public LockStartedEventArgs(TimeSpan duration)
    {
        Duration = duration;
    }

    public TimeSpan Duration { get; }
}

public sealed class FocusTickEventArgs : EventArgs
{
    public FocusTickEventArgs(TimeSpan? lockRemaining, TimeSpan lockDuration, TimeSpan? nextBreakIn)
    {
        LockRemaining = lockRemaining;
        LockDuration = lockDuration;
        NextBreakIn = nextBreakIn;
    }

    public TimeSpan? LockRemaining { get; }
    public TimeSpan LockDuration { get; }
    public TimeSpan? NextBreakIn { get; }
}

/// <summary>
/// Owns the focus schedule. All events are raised on the UI thread.
/// </summary>
public sealed class FocusTimerService : IDisposable
{
    private static readonly TimeSpan MissedBreakGrace = TimeSpan.FromMinutes(2);

    private readonly DispatcherTimer _timer;
    private DateTimeOffset? _nextBreakAt;
    private DateTimeOffset? _lockEndsAt;
    private TimeSpan _currentLockDuration;
    private bool _started;
    private bool _disposed;

    public FocusTimerService()
    {
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += OnTimerTick;
    }

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(20);
    public TimeSpan LockDuration { get; set; } = TimeSpan.FromSeconds(20);

    public bool IsPaused { get; private set; }
    public bool IsLocked => _lockEndsAt is not null;
    public bool IsStarted => _started;

    public TimeSpan? TimeUntilNextBreak
    {
        get
        {
            if (IsPaused || IsLocked || _nextBreakAt is null)
            {
                return null;
            }

            var remaining = _nextBreakAt.Value - DateTimeOffset.UtcNow;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }
    }

    public TimeSpan? LockTimeRemaining
    {
        get
        {
            if (_lockEndsAt is null)
            {
                return null;
            }

            var remaining = _lockEndsAt.Value - DateTimeOffset.UtcNow;
            return remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;
        }
    }

    public event EventHandler? StateChanged;
    public event EventHandler<LockStartedEventArgs>? LockStarted;
    public event EventHandler? LockEnded;
    public event EventHandler<FocusTickEventArgs>? Tick;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        if (!IsPaused && !IsLocked)
        {
            ScheduleNextBreak();
        }

        _timer.Start();
        RaiseStateChanged();
    }

    public void Stop()
    {
        _timer.Stop();
        _started = false;
        _nextBreakAt = null;
        _lockEndsAt = null;
        RaiseStateChanged();
    }

    public void Pause()
    {
        if (IsPaused)
        {
            return;
        }

        IsPaused = true;
        _nextBreakAt = null;
        RaiseStateChanged();
    }

    public void Resume()
    {
        if (!IsPaused)
        {
            return;
        }

        IsPaused = false;
        if (!IsLocked)
        {
            ScheduleNextBreak();
        }

        RaiseStateChanged();
    }

    public void TogglePause()
    {
        if (IsPaused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    /// <summary>
    /// Restarts the countdown using the current interval.
    /// A break that is already in progress is not cut short.
    /// </summary>
    public void ResetSchedule()
    {
        if (IsLocked)
        {
            return;
        }

        if (IsPaused)
        {
            _nextBreakAt = null;
        }
        else
        {
            ScheduleNextBreak();
        }

        RaiseStateChanged();
    }

    public void LockNow()
    {
        if (IsLocked || _disposed)
        {
            return;
        }

        BeginLock();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        if (IsLocked)
        {
            var remaining = _lockEndsAt!.Value - now;
            if (remaining <= TimeSpan.Zero)
            {
                EndLock();
                return;
            }

            Tick?.Invoke(this, new FocusTickEventArgs(remaining, _currentLockDuration, null));
            return;
        }

        if (!IsPaused && _nextBreakAt is { } nextBreak && now >= nextBreak)
        {
            var overdue = now - nextBreak;
            if (overdue > MissedBreakGrace)
            {
                // Most likely the machine was asleep. Locking immediately on wake is hostile.
                Log.Info($"Skipped a missed break ({overdue.TotalMinutes:0.#} minutes overdue).");
                ScheduleNextBreak();
                RaiseStateChanged();
            }
            else
            {
                BeginLock();
            }
        }

        Tick?.Invoke(this, new FocusTickEventArgs(null, LockDuration, TimeUntilNextBreak));
    }

    private void BeginLock()
    {
        _currentLockDuration = LockDuration;
        _lockEndsAt = DateTimeOffset.UtcNow + _currentLockDuration;
        _nextBreakAt = null;

        RaiseStateChanged();

        try
        {
            LockStarted?.Invoke(this, new LockStartedEventArgs(_currentLockDuration));
        }
        catch (Exception ex)
        {
            Log.Error("A lock-started handler failed.", ex);
        }
    }

    private void EndLock()
    {
        _lockEndsAt = null;
        if (!IsPaused)
        {
            ScheduleNextBreak();
        }

        RaiseStateChanged();

        try
        {
            LockEnded?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Log.Error("A lock-ended handler failed.", ex);
        }
    }

    private void ScheduleNextBreak()
    {
        var interval = Interval;
        if (interval < TimeSpan.FromMinutes(1))
        {
            interval = TimeSpan.FromMinutes(1);
        }

        _nextBreakAt = DateTimeOffset.UtcNow + interval;
    }

    private void RaiseStateChanged()
    {
        try
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Log.Error("A timer-state handler failed.", ex);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Stop();
        _timer.Tick -= OnTimerTick;
    }
}
