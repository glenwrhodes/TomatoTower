using TomatoTower.Core;

namespace TomatoTower.Tests;

public class WeeklyStatsTests
{
    // Thursday 8 January 2026; its week runs Monday 5 to Sunday 11.
    static readonly DateOnly Thursday = new(2026, 1, 8);
    static readonly DateOnly Monday = new(2026, 1, 5);
    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    static WorkSession EndingAt(DateOnly day, int hour, int minute, int? taskId = null)
    {
        var end = day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc);
        return new WorkSession(end - Min(25), end, Min(25), taskId);
    }

    [Theory]
    [InlineData(2026, 1, 5, 2026, 1, 5)]    // Monday is its own start
    [InlineData(2026, 1, 8, 2026, 1, 5)]    // Thursday
    [InlineData(2026, 1, 11, 2026, 1, 5)]   // Sunday belongs to the week before it
    [InlineData(2026, 1, 12, 2026, 1, 12)]  // next Monday starts a new week
    public void Weeks_run_Monday_to_Sunday(int y, int m, int d, int ey, int em, int ed)
    {
        Assert.Equal(new DateOnly(ey, em, ed), WeeklyStats.WeekStart(new DateOnly(y, m, d)));
    }

    [Fact]
    public void An_empty_week_has_seven_empty_days()
    {
        var week = WeeklyStats.For([], Thursday, TimeZoneInfo.Utc);
        Assert.Equal(Monday, week.Monday);
        Assert.Equal(new DateOnly(2026, 1, 11), week.Sunday);
        Assert.Equal(7, week.Days.Count);
        Assert.All(week.Days, d => Assert.Equal(0, d.Count));
        Assert.Equal(0, week.Total);
        Assert.Equal(TimeSpan.Zero, week.TotalFocus);
    }

    [Fact]
    public void Sessions_land_on_their_day_in_finishing_order_with_their_task_shades()
    {
        var sessions = new[]
        {
            EndingAt(Thursday, 11, 0, taskId: 2),
            EndingAt(Monday, 9, 25, taskId: 1),
            EndingAt(Thursday, 9, 25, taskId: 1),
            EndingAt(Thursday, 10, 0),               // no task
            EndingAt(new DateOnly(2026, 1, 4), 9, 0), // Sunday before: last week
            EndingAt(new DateOnly(2026, 1, 12), 9, 0) // Monday after: next week
        };

        var week = WeeklyStats.For(sessions, Thursday, TimeZoneInfo.Utc);

        Assert.Equal([1, 0, 0, 3, 0, 0, 0], week.Days.Select(d => d.Count));
        Assert.Equal([TaskShades.For(1), null, TaskShades.For(2)], week.Days[3].Shades);
        Assert.Equal(4, week.Total);
        Assert.Equal(Min(100), week.TotalFocus);
        Assert.Equal(3, week.MaxPerDay);
    }

    [Fact]
    public void Days_follow_the_local_time_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Test+10", TimeSpan.FromHours(10), "Test+10", "Test+10");
        // 20:00 UTC on Sunday 11 Jan is 06:00 on Monday 12 Jan in UTC+10: next week there.
        var late = EndingAt(new DateOnly(2026, 1, 11), 20, 0);
        Assert.Equal(1, WeeklyStats.For([late], Thursday, TimeZoneInfo.Utc).Total);
        Assert.Equal(0, WeeklyStats.For([late], Thursday, zone).Total);
    }

    [Fact]
    public void Todays_column_matches_todays_tower()
    {
        var log = new SessionLog();
        log.Add(EndingAt(Thursday, 9, 25, 1));
        log.Add(EndingAt(Thursday, 10, 0, 3));
        log.Add(EndingAt(Thursday, 10, 30, 2));
        var tower = log.OnDay(Thursday, TimeZoneInfo.Utc).Select(s => TaskShades.For(s.TaskId));
        var column = WeeklyStats.For(log.Sessions, Thursday, TimeZoneInfo.Utc).Days[3].Shades;
        Assert.Equal(tower, column);
    }
}

public class WeekChartLayoutTests
{
    static Week WeekWith(params int[] counts) => new(
        new DateOnly(2026, 1, 5),
        counts.Select((n, i) => new DayColumn(new DateOnly(2026, 1, 5).AddDays(i), Enumerable.Repeat<int?>(0, n).ToList())).ToList(),
        TimeSpan.Zero);

    [Fact]
    public void Seven_equal_bars_left_to_right_inside_the_area()
    {
        var g = WeekChartLayout.Compute(WeekWith(1, 2, 3, 0, 0, 0, 0), 700, 300);
        Assert.Equal(7, g.Bars.Count);
        Assert.All(g.Bars, b => Assert.Equal(100 * WeekChartLayout.BarWidthFraction, b.Width, 6));
        for (int i = 1; i < 7; i++) Assert.True(g.Bars[i].X > g.Bars[i - 1].X + g.Bars[i - 1].Width);
        Assert.True(g.Bars[0].X > 0 && g.Bars[6].X + g.Bars[6].Width < 700);
    }

    [Fact]
    public void Each_session_is_one_equal_segment_stacked_from_the_bottom()
    {
        var g = WeekChartLayout.Compute(WeekWith(0, 3, 0, 0, 0, 0, 0), 700, 300);
        var segs = g.Bars[1].Segments;
        Assert.Equal(3, segs.Count);
        Assert.All(segs, s => Assert.Equal(segs[0].Height, s.Height, 6));
        Assert.True(segs[0].Y + segs[0].Height <= 300 && segs[0].Y + segs[0].Height > 297);
        Assert.True(segs[1].Y + segs[1].Height <= segs[0].Y);
        Assert.Empty(g.Bars[0].Segments);
    }

    [Theory]
    [InlineData(new[] { 1, 0, 0, 0, 0, 0, 0 }, 4)]   // small weeks still use a scale of 4
    [InlineData(new[] { 5, 0, 0, 0, 0, 0, 0 }, 6)]   // rounded up to even
    [InlineData(new[] { 2, 9, 3, 0, 0, 0, 0 }, 10)]
    public void The_scale_fits_the_busiest_day(int[] counts, int expectedScale)
    {
        var g = WeekChartLayout.Compute(WeekWith(counts), 700, 300);
        Assert.Equal(expectedScale, g.ScaleMax);
        Assert.All(g.Bars.SelectMany(b => b.Segments), s => Assert.True(s.Y >= 0));
    }

    [Fact]
    public void Gridlines_every_session_on_small_scales_every_second_on_large()
    {
        Assert.Equal(1, WeekChartLayout.GridStep(4));
        Assert.Equal(1, WeekChartLayout.GridStep(6));
        Assert.Equal(2, WeekChartLayout.GridStep(10));
    }
}

public class ChartAnimationTests
{
    static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

    [Fact]
    public void Bars_start_flat_grow_in_turn_and_end_full()
    {
        Assert.Equal(0, ChartAnimation.BarProgress(TimeSpan.Zero, 0));
        double monday = ChartAnimation.BarProgress(S(0.2), 0), sunday = ChartAnimation.BarProgress(S(0.2), 6);
        Assert.InRange(monday, 0.01, 0.99);
        Assert.Equal(0, sunday);                                   // Sunday hasn't started yet
        Assert.All(Enumerable.Range(0, 7), i => Assert.Equal(1, ChartAnimation.BarProgress(ChartAnimation.Duration, i)));
        Assert.True(ChartAnimation.IsFinished(ChartAnimation.Duration));
        Assert.False(ChartAnimation.IsFinished(ChartAnimation.Duration - S(0.01)));
    }

    [Fact]
    public void Growth_eases_out_never_shrinking()
    {
        double previous = 0, previousStep = double.MaxValue;
        for (int ms = 50; ms <= 700; ms += 50)
        {
            double p = ChartAnimation.BarProgress(TimeSpan.FromMilliseconds(ms), 0);
            double step = p - previous;
            Assert.True(step >= 0);
            Assert.True(step <= previousStep + 1e-9, "growth should slow down towards the end");
            previous = p;
            previousStep = step;
        }
    }
}
