using EyeProtection.Models;
using EyeProtection.Services;
using Xunit;

namespace EyeProtection.Tests;

public sealed class FocusTimerServiceTests
{
    private sealed class TestClock
    {
        public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan value) => UtcNow += value;
    }

    private static (FocusTimerService Timer, TestClock Clock) Create(
        BreakKind kind = BreakKind.Eye,
        int intervalMinutes = 1,
        int lockSeconds = 20)
    {
        var clock = new TestClock();
        var timer = new FocusTimerService(() => clock.UtcNow, useDispatcherTimer: false)
        {
            Kind = kind,
            Interval = TimeSpan.FromMinutes(intervalMinutes),
            LockDuration = TimeSpan.FromSeconds(lockSeconds)
        };

        return (timer, clock);
    }

    [Fact]
    public void DueBreakStartsLock()
    {
        var (timer, clock) = Create();
        using var _ = timer;
        LockStartedEventArgs? started = null;
        timer.LockStarted += (_, e) => started = e;

        timer.Start();
        clock.Advance(TimeSpan.FromMinutes(1));
        timer.TickOnce();

        Assert.True(timer.IsLocked);
        Assert.NotNull(started);
        Assert.Equal(TimeSpan.FromSeconds(20), started!.Duration);
        Assert.Equal(BreakKind.Eye, timer.Kind);
    }

    [Fact]
    public void SuppressedBreakDoesNotStart()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        timer.Suppress();
        clock.Advance(TimeSpan.FromMinutes(2));
        timer.TickOnce();

        Assert.False(timer.IsLocked);
        Assert.Null(timer.TimeUntilNextBreak);
    }

    [Fact]
    public void ReleaseSuppressionStartsAnOverdueBreak()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        timer.Suppress();
        clock.Advance(TimeSpan.FromMinutes(2));
        timer.TickOnce();
        Assert.False(timer.IsLocked);

        timer.ReleaseSuppression();

        Assert.True(timer.IsLocked);
    }

    [Fact]
    public void ReleaseSuppressionDoesNotStartAnEarlyBreak()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        timer.Suppress();
        clock.Advance(TimeSpan.FromSeconds(30));
        timer.ReleaseSuppression();

        Assert.False(timer.IsLocked);
        Assert.NotNull(timer.TimeUntilNextBreak);
    }

    [Fact]
    public void ReleaseSuppressionSkipsALongMissedBreak()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        timer.Suppress();
        clock.Advance(TimeSpan.FromMinutes(15));
        timer.TickOnce();

        timer.ReleaseSuppression();

        Assert.False(timer.IsLocked);
        Assert.NotNull(timer.TimeUntilNextBreak);
    }

    [Fact]
    public void MissedBreakIsSkippedOnWake()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        clock.Advance(TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(1));
        timer.TickOnce();

        Assert.False(timer.IsLocked);
        Assert.NotNull(timer.TimeUntilNextBreak);
    }

    [Fact]
    public void LockEndsAndSchedulesTheNextBreak()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        clock.Advance(TimeSpan.FromMinutes(1));
        timer.TickOnce();
        Assert.True(timer.IsLocked);

        clock.Advance(TimeSpan.FromSeconds(20));
        timer.TickOnce();

        Assert.False(timer.IsLocked);
        Assert.NotNull(timer.TimeUntilNextBreak);
    }

    [Fact]
    public void PausePreventsBreak()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        timer.Pause();
        clock.Advance(TimeSpan.FromMinutes(2));
        timer.TickOnce();

        Assert.False(timer.IsLocked);
    }

    [Fact]
    public void LockNowRequiresAStartedSchedule()
    {
        var (timer, _) = Create();
        using var __ = timer;

        timer.LockNow();
        Assert.False(timer.IsLocked);

        timer.Start();
        timer.LockNow();
        Assert.True(timer.IsLocked);
    }

    [Fact]
    public void BodyKindIsPreserved()
    {
        var (timer, clock) = Create(BreakKind.Body, intervalMinutes: 120, lockSeconds: 120);
        using var _ = timer;
        LockStartedEventArgs? started = null;
        timer.LockStarted += (_, e) => started = e;

        timer.Start();
        clock.Advance(TimeSpan.FromMinutes(120));
        timer.TickOnce();

        Assert.True(timer.IsLocked);
        Assert.Equal(BreakKind.Body, timer.Kind);
        Assert.Equal(TimeSpan.FromMinutes(2), started!.Duration);
    }

    [Fact]
    public void WaterKindIsPreserved()
    {
        var (timer, clock) = Create(BreakKind.Water, intervalMinutes: 90, lockSeconds: 40);
        using var _ = timer;
        LockStartedEventArgs? started = null;
        timer.LockStarted += (_, e) => started = e;

        timer.Start();
        clock.Advance(TimeSpan.FromMinutes(90));
        timer.TickOnce();

        Assert.True(timer.IsLocked);
        Assert.Equal(BreakKind.Water, timer.Kind);
        Assert.Equal(TimeSpan.FromSeconds(40), started!.Duration);
    }

    [Fact]
    public void ResetScheduleWhileSuppressedClearsDueTime()
    {
        var (timer, clock) = Create();
        using var _ = timer;

        timer.Start();
        var before = timer.TimeUntilNextBreak;
        Assert.NotNull(before);

        timer.Suppress();
        timer.ResetSchedule();
        Assert.Null(timer.TimeUntilNextBreak);

        clock.Advance(TimeSpan.FromSeconds(5));
        timer.ReleaseSuppression();

        Assert.False(timer.IsLocked);
        Assert.NotNull(timer.TimeUntilNextBreak);
        Assert.True(timer.TimeUntilNextBreak >= TimeSpan.FromSeconds(50));
    }
}
