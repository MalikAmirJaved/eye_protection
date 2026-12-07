using System;
using Avalonia.Threading;
using EyeProtection.Models;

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
    private static readonly TimeSpan SuppressedBreakGrace = TimeSpan.FromMinutes(10);

    private readonly DispatcherTimer? _timer;
    private readonly Func<DateTimeOffset> _clock;
    private DateTimeOffset? _nextBreakAt;
    private DateTimeOffset? _lockEndsAt;
    private TimeSpan _currentLockDuration;
    private bool _started;
    private bool _disposed;

    public FocusTimerService(Func<DateTimeOffset>? clock = null, bool useDispatcherTimer = true)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);

        if (!useDispatcherTimer)
        {
            return;
        }

        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += OnTimerTick;
    }

    public BreakKind Kind { get; init; } = BreakKind.Eye;

    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(20);
    public TimeSpan LockDuration { get; set; } = TimeSpan.FromSeconds(20);

    public bool IsPaused { get; private set; }

    /// <summary>
    /// True while another break owns the shared lock. The schedule keeps its
    /// due time so it can start immediately after the other break ends.
    /// </summary>
    public bool IsSuppressed { get; private set; }

    public bool IsLocked => _lockEndsAt is not null;
    public bool IsStarted => _started;

    public TimeSpan? TimeUntilNextBreak
    {
        get
        {
            if (IsPaused || IsLocked || IsSuppressed || _nextBreakAt is null)
            {
                return null;
            }

            var remaining = _nextBreakAt.Value - _clock();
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

            var remaining = _lockEndsAt.Value - _clock();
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
        if (!IsPaused && !IsLocked && !IsSuppressed)
        {
            ScheduleNextBreak();
        }

        _timer?.Start();
        RaiseStateChanged();
    }

    public void Stop()
    {
        _timer?.Stop();
        _started = false;
        IsSuppressed = false;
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
        if (!IsLocked && !IsSuppressed)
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
    /// Prevents this schedule from taking the shared lock while another break
    /// is active. The due time is kept so the break can start right after.
    /// </summary>
    public void Suppress()
    {
        if (IsSuppressed)
        {
            return;
        }

        IsSuppressed = true;
        RaiseStateChanged();
    }

    /// <summary>
    /// Releases a suppressed schedule. If a break became due while the other
    /// break was running, it starts now unless the machine was asleep long
    /// enough that firing would be hostile.
    /// </summary>
    public void ReleaseSuppression()
    {
        if (!IsSuppressed)
        {
            return;
        }

        IsSuppressed = false;

        if (!_started || IsPaused || IsLocked)
        {
            RaiseStateChanged();
            return;
        }

        var now = _clock();
        if (_nextBreakAt is { } due && now >= due)
        {
            if (now - due > SuppressedBreakGrace)
            {
                Log.Info($"Skipped a missed {Kind.ToString().ToLowerInvariant()} break ({now - due} overdue).");
                ScheduleNextBreak();
                RaiseStateChanged();
                return;
            }

            BeginLock();
            return;
        }

        if (_nextBreakAt is null)
        {
            ScheduleNextBreak();
        }

        RaiseStateChanged();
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

        if (IsPaused || IsSuppressed)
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
        if (IsLocked || IsSuppressed || !_started || _disposed)
        {
            return;
        }

        BeginLock();
    }

    /// <summary>
    /// Runs one scheduling tick without the platform timer. Used by tests to
    /// exercise due, suppressed, and missed-break behavior deterministically.
    /// </summary>
    internal void TickOnce() => OnTimerTick(this, EventArgs.Empty);

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var now = _clock();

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

        if (IsSuppressed)
        {
            Tick?.Invoke(this, new FocusTickEventArgs(null, LockDuration, null));
            return;
        }

        if (!IsPaused && _nextBreakAt is { } nextBreak && now >= nextBreak)
        {
            var overdue = now - nextBreak;
            if (overdue > MissedBreakGrace)
            {
                // Most likely the machine was asleep. Locking immediately on wake is hostile.
                Log.Info($"Skipped a missed {Kind.ToString().ToLowerInvariant()} break ({overdue.TotalMinutes:0.#} minutes overdue).");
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
        _lockEndsAt = _clock() + _currentLockDuration;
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

        _nextBreakAt = _clock() + interval;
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
        _timer?.Stop();
        if (_timer is not null)
        {
            _timer.Tick -= OnTimerTick;
        }
    }
}
