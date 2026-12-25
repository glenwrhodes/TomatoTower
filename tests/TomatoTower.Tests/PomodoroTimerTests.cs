using TomatoTower.Core;

namespace TomatoTower.Tests;

public class PomodoroTimerTests
{
    static readonly DateTime T0 = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);
    readonly ManualClock _clock = new(T0);

    PomodoroTimer NewTimer() => new(_clock, TimeSpan.FromMinutes(25));

    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    [Fact]
    public void New_timer_is_ready_with_full_time_and_does_not_move()
    {
        var t = NewTimer();
        _clock.Advance(Min(5));
        Assert.Equal(TimerState.Ready, t.State);
        Assert.Equal(Min(25), t.Remaining);
    }

    [Fact]
    public void Running_timer_counts_down_with_the_clock()
    {
        var t = NewTimer();
        t.Start();
        _clock.Advance(TimeSpan.FromSeconds(90));
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(Min(23.5), t.Remaining);
    }

    [Fact]
    public void Pause_freezes_and_start_carries_on_from_the_same_time()
    {
        var t = NewTimer();
        t.Start();
        _clock.Advance(Min(10));
        t.Pause();
        _clock.Advance(Min(60));                 // a long pause costs nothing
        Assert.Equal(TimerState.Paused, t.State);
        Assert.Equal(Min(15), t.Remaining);

        t.Start();
        _clock.Advance(Min(5));
        Assert.Equal(Min(10), t.Remaining);
    }

    [Fact]
    public void Toggle_alternates_between_running_and_paused()
    {
        var t = NewTimer();
        t.Toggle();
        Assert.Equal(TimerState.Running, t.State);
        t.Toggle();
        Assert.Equal(TimerState.Paused, t.State);
        t.Toggle();
        Assert.Equal(TimerState.Running, t.State);
    }

    [Fact]
    public void Start_while_running_and_pause_while_not_running_change_nothing()
    {
        var t = NewTimer();
        t.Pause();
        Assert.Equal(TimerState.Ready, t.State);

        t.Start();
        _clock.Advance(Min(2));
        t.Start();                                // must not restart the countdown
        Assert.Equal(Min(23), t.Remaining);
    }

    [Fact]
    public void Reaching_zero_finishes_once_even_if_ticked_late()
    {
        var t = NewTimer();
        int finished = 0;
        t.Finished += (_, _) => finished++;
        t.Start();

        _clock.Advance(Min(24));
        t.Tick();
        Assert.Equal(0, finished);

        _clock.Advance(Min(3));                   // the tick arrives 2 minutes late
        t.Tick();
        t.Tick();
        Assert.Equal(1, finished);
        Assert.Equal(TimerState.Finished, t.State);
        Assert.Equal(TimeSpan.Zero, t.Remaining);
    }

    [Fact]
    public void Pausing_after_time_is_up_finishes_instead()
    {
        var t = NewTimer();
        int finished = 0;
        t.Finished += (_, _) => finished++;
        t.Start();
        _clock.Advance(Min(26));
        t.Pause();
        Assert.Equal(TimerState.Finished, t.State);
        Assert.Equal(1, finished);
    }

    [Fact]
    public void Start_after_finished_begins_a_fresh_session()
    {
        var t = NewTimer();
        t.Start();
        _clock.Advance(Min(25));
        t.Tick();
        t.Start();
        _clock.Advance(Min(1));
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(Min(24), t.Remaining);
    }

    [Fact]
    public void Clock_going_backwards_does_not_add_time()
    {
        var t = NewTimer();
        t.Start();
        _clock.Set(T0 - Min(10));
        Assert.Equal(Min(25), t.Remaining);
    }

    [Fact]
    public void Length_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PomodoroTimer(_clock, TimeSpan.Zero));
    }
}
