using TomatoTower.Core;

namespace TomatoTower.Tests;

public class PomodoroTimerTests
{
    static readonly DateTime T0 = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);
    readonly ManualClock _clock = new(T0);
    readonly List<PhaseCompletedEventArgs> _completed = [];

    PomodoroTimer NewTimer()
    {
        var t = new PomodoroTimer(_clock); // 25 / 5 / 15, long break every 4th
        t.PhaseCompleted += (_, e) => _completed.Add(e);
        return t;
    }

    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    void Run(PomodoroTimer t, double minutes)
    {
        _clock.Advance(Min(minutes));
        t.Tick();
    }

    // ---- single phase behaviour -------------------------------------------------------------

    [Fact]
    public void New_timer_is_ready_in_work_with_full_time_and_does_not_move()
    {
        var t = NewTimer();
        _clock.Advance(Min(5));
        Assert.Equal(Phase.Work, t.Phase);
        Assert.Equal(TimerState.Ready, t.State);
        Assert.Equal(Min(25), t.Remaining);
    }

    [Fact]
    public void Running_timer_counts_down_with_the_clock()
    {
        var t = NewTimer();
        t.Start();
        _clock.Advance(TimeSpan.FromSeconds(90));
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
    public void Clock_going_backwards_does_not_add_time()
    {
        var t = NewTimer();
        t.Start();
        _clock.Set(T0 - Min(10));
        Assert.Equal(Min(25), t.Remaining);
    }

    // ---- moving between phases --------------------------------------------------------------

    [Fact]
    public void Work_running_out_starts_a_short_break_straight_away()
    {
        var t = NewTimer();
        t.Start();
        Run(t, 25);
        Assert.Equal(Phase.ShortBreak, t.Phase);
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(Min(5), t.Remaining);

        var e = Assert.Single(_completed);
        Assert.Equal(Phase.Work, e.Phase);
        Assert.Equal(T0, e.StartedUtc);
        Assert.Equal(T0 + Min(25), e.EndedUtc);
        Assert.False(e.Skipped);
    }

    [Fact]
    public void Break_running_out_goes_back_to_work()
    {
        var t = NewTimer();
        t.Start();
        Run(t, 25);
        Run(t, 5);
        Assert.Equal(Phase.Work, t.Phase);
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(Min(25), t.Remaining);
    }

    [Fact]
    public void Every_fourth_break_is_a_long_break()
    {
        var t = NewTimer();
        t.Start();
        var breaks = new List<Phase>();
        for (int i = 0; i < 8; i++)
        {
            Run(t, 25);                           // work runs out
            breaks.Add(t.Phase);
            Run(t, t.PhaseLength.TotalMinutes);   // break runs out
        }
        Assert.Equal(
            [Phase.ShortBreak, Phase.ShortBreak, Phase.ShortBreak, Phase.LongBreak,
             Phase.ShortBreak, Phase.ShortBreak, Phase.ShortBreak, Phase.LongBreak],
            breaks);
        Assert.Equal(Min(15), t.Settings.LengthOf(Phase.LongBreak));
    }

    [Fact]
    public void A_late_tick_catches_up_through_several_phases_exactly()
    {
        var t = NewTimer();
        t.Start();
        Run(t, 25 + 5 + 3);                       // whole work + whole break + 3 min, in one tick
        Assert.Equal(Phase.Work, t.Phase);
        Assert.Equal(Min(22), t.Remaining);
        Assert.Equal([T0 + Min(25), T0 + Min(30)], _completed.Select(e => e.EndedUtc));
        Assert.Equal([T0, T0 + Min(25)], _completed.Select(e => e.StartedUtc)); // the break started when work ended
    }

    [Fact]
    public void Pausing_after_time_is_up_moves_on_and_pauses_the_next_phase()
    {
        var t = NewTimer();
        t.Start();
        _clock.Advance(Min(26));                  // no tick yet
        t.Pause();
        Assert.Equal(Phase.ShortBreak, t.Phase);
        Assert.Equal(TimerState.Paused, t.State);
        Assert.Equal(Min(4), t.Remaining);        // the break began at the 25 minute mark
    }

    // ---- skip -------------------------------------------------------------------------------

    [Fact]
    public void Skip_while_running_starts_the_next_phase_running_at_full_length()
    {
        var t = NewTimer();
        t.Start();
        Run(t, 7);
        t.Skip();
        Assert.Equal(Phase.ShortBreak, t.Phase);
        Assert.Equal(TimerState.Running, t.State);
        Assert.Equal(Min(5), t.Remaining);
        _clock.Advance(Min(1));
        Assert.Equal(Min(4), t.Remaining);

        var e = Assert.Single(_completed);
        Assert.True(e.Skipped);
        Assert.Equal(Phase.Work, e.Phase);
        Assert.Equal(T0 + Min(7), e.EndedUtc);
    }

    [Fact]
    public void Skip_while_paused_or_ready_leaves_the_next_phase_waiting()
    {
        var t = NewTimer();
        t.Skip();                                  // from Ready
        Assert.Equal(Phase.ShortBreak, t.Phase);
        Assert.Equal(TimerState.Ready, t.State);

        t.Start();
        Run(t, 2);
        t.Pause();
        t.Skip();                                  // from Paused
        Assert.Equal(Phase.Work, t.Phase);
        Assert.Equal(TimerState.Ready, t.State);
        _clock.Advance(Min(10));
        Assert.Equal(Min(25), t.Remaining);
    }

    [Fact]
    public void Skipped_breaks_still_count_toward_the_long_break()
    {
        var t = NewTimer();
        var seen = new List<Phase>();
        for (int i = 0; i < 4; i++)
        {
            t.Skip();                              // skip work
            seen.Add(t.Phase);
            t.Skip();                              // skip the break
        }
        Assert.Equal([Phase.ShortBreak, Phase.ShortBreak, Phase.ShortBreak, Phase.LongBreak], seen);
    }

    // ---- settings ---------------------------------------------------------------------------

    [Fact]
    public void Custom_lengths_are_used()
    {
        var t = new PomodoroTimer(_clock, new TimerSettings(Min(50), Min(10), Min(30), 2));
        t.Start();
        Run(t, 50);
        Assert.Equal(Min(10), t.Remaining);
        Run(t, 10);
        Run(t, 50);
        Assert.Equal(Phase.LongBreak, t.Phase);
        Assert.Equal(Min(30), t.Remaining);
    }

    [Theory]
    [InlineData(0, 5, 15, 4)]
    [InlineData(25, 0, 15, 4)]
    [InlineData(25, 5, -1, 4)]
    [InlineData(25, 5, 15, 0)]
    public void Invalid_settings_are_rejected(double work, double shortBreak, double longBreak, int every)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new PomodoroTimer(_clock, new TimerSettings(Min(work), Min(shortBreak), Min(longBreak), every)));
    }
}
