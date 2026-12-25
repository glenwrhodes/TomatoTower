using TomatoTower.Core;

namespace TomatoTower.Tests;

public class SessionLogTests
{
    static readonly DateTime T0 = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);
    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    [Fact]
    public void Only_work_sessions_that_run_out_are_recorded()
    {
        var clock = new ManualClock(T0);
        var timer = new PomodoroTimer(clock);
        var log = new SessionLog();
        log.Track(timer);

        timer.Start();
        clock.Advance(Min(25)); timer.Tick();     // work runs out      -> recorded
        clock.Advance(Min(5)); timer.Tick();      // break runs out     -> not a work session
        clock.Advance(Min(10)); timer.Skip();     // work skipped       -> not recorded
        timer.Skip();                             // break skipped
        clock.Advance(Min(25)); timer.Tick();     // work runs out      -> recorded

        Assert.Equal(2, log.Sessions.Count);
        Assert.Equal(new WorkSession(T0, T0 + Min(25), Min(25)), log.Sessions[0]);
        Assert.Equal(T0 + Min(40), log.Sessions[1].StartUtc);
        Assert.Equal(T0 + Min(65), log.Sessions[1].EndUtc);
    }

    [Fact]
    public void A_paused_session_keeps_its_real_start_and_full_focus_length()
    {
        var clock = new ManualClock(T0);
        var timer = new PomodoroTimer(clock);
        var log = new SessionLog();
        log.Track(timer);

        timer.Start();
        clock.Advance(Min(10)); timer.Pause();
        clock.Advance(Min(30)); timer.Start();
        clock.Advance(Min(15)); timer.Tick();

        var s = Assert.Single(log.Sessions);
        Assert.Equal(T0, s.StartUtc);
        Assert.Equal(T0 + Min(55), s.EndUtc);
        Assert.Equal(Min(25), s.Focus);
    }

    [Fact]
    public void OnDay_uses_the_local_day_the_session_ended()
    {
        // A zone 5 hours behind UTC, with no daylight saving, so the test is the same everywhere.
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test-5", TimeSpan.FromHours(-5), "Test-5", "Test-5");
        var log = new SessionLog();
        var day = new DateOnly(2026, 12, 25);

        log.Add(new WorkSession(Utc(25, 4, 0), Utc(25, 4, 25), Min(25)));   // 23:25 on the 24th local
        log.Add(new WorkSession(Utc(25, 4, 50), Utc(25, 5, 15), Min(25)));  // runs over local midnight: ends 00:15 on the 25th
        log.Add(new WorkSession(Utc(25, 15, 0), Utc(25, 15, 25), Min(25))); // 10:25 on the 25th
        log.Add(new WorkSession(Utc(26, 4, 40), Utc(26, 5, 5), Min(25)));   // 00:05 on the 26th local

        Assert.Equal(2, log.OnDay(day, zone).Count);
        Assert.Single(log.OnDay(day.AddDays(-1), zone));
        Assert.Single(log.OnDay(day.AddDays(1), zone));
    }

    [Fact]
    public void Each_session_is_credited_to_the_task_active_when_it_finishes()
    {
        var clock = new ManualClock(T0);
        var timer = new PomodoroTimer(clock);
        var tasks = new TaskList();
        var log = new SessionLog();
        log.Track(timer, tasks);
        var intro = tasks.Add("Write the intro")!;     // becomes active
        var email = tasks.Add("Email Sam")!;

        timer.Start();
        clock.Advance(Min(25)); timer.Tick();          // -> intro
        clock.Advance(Min(5)); timer.Tick();
        clock.Advance(Min(20));
        tasks.Select(email.Id);                        // switched part way through
        clock.Advance(Min(5)); timer.Tick();           // -> email (active at the finish)
        clock.Advance(Min(5)); timer.Tick();
        tasks.Select(null);
        clock.Advance(Min(25)); timer.Tick();          // -> no task

        Assert.Equal([intro.Id, email.Id, null], log.Sessions.Select(s => s.TaskId));
        Assert.Equal(1, log.CountFor(intro.Id));
        Assert.Equal(1, log.CountFor(email.Id));
        Assert.Equal(0, log.CountFor(999));
    }

    [Fact]
    public void Tracking_without_a_task_list_records_no_task()
    {
        var clock = new ManualClock(T0);
        var timer = new PomodoroTimer(clock);
        var log = new SessionLog();
        log.Track(timer);
        timer.Start();
        clock.Advance(Min(25)); timer.Tick();
        Assert.Null(Assert.Single(log.Sessions).TaskId);
    }

    [Fact]
    public void SessionAdded_is_raised_for_each_session()
    {
        var log = new SessionLog();
        int raised = 0;
        log.SessionAdded += (_, _) => raised++;
        log.Add(new WorkSession(T0, T0 + Min(25), Min(25)));
        Assert.Equal(1, raised);
    }

    static DateTime Utc(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);
}
