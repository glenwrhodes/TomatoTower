namespace TomatoTower.Core;

/// <summary>One day's bar: its column position and one segment per session, bottom first.</summary>
public sealed record BarGeometry(double X, double Width, IReadOnlyList<BlockRect> Segments)
{
    public double Top => Segments.Count == 0 ? double.NaN : Segments[^1].Y;
}

/// <summary>The chart's scale (sessions at the top gridline) and its seven bars.</summary>
public sealed record ChartGeometry(int ScaleMax, double UnitHeight, IReadOnlyList<BarGeometry> Bars);

/// <summary>Where the week chart's bars go inside its plot area (origin top-left, y downward,
/// bars standing on the bottom edge). Every session is one equal-height segment, so a bar is a
/// small tower; the scale is at least <see cref="MinScale"/> and always even so gridlines can
/// fall on whole numbers.</summary>
public static class WeekChartLayout
{
    public const int MinScale = 4;
    public const double BarWidthFraction = 0.56;

    public static ChartGeometry Compute(Week week, double width, double height)
    {
        int max = Math.Max(MinScale, week.MaxPerDay);
        int scale = max % 2 == 0 ? max : max + 1;
        double unit = height > 0 ? height / scale : 0;
        double gap = Math.Min(3, unit * 0.12);
        double slot = width / 7;
        double barWidth = slot * BarWidthFraction;

        var bars = week.Days.Select((day, i) =>
        {
            double x = i * slot + (slot - barWidth) / 2;
            var segments = Enumerable.Range(0, day.Count)
                .Select(j => new BlockRect(x, height - (j + 1) * unit + gap / 2, barWidth, unit - gap))
                .ToList();
            return new BarGeometry(x, barWidth, segments);
        }).ToList();

        return new ChartGeometry(scale, unit, bars);
    }

    /// <summary>Gridline step: every session for small scales, every second one for larger.</summary>
    public static int GridStep(int scaleMax) => scaleMax <= 6 ? 1 : 2;
}

/// <summary>How far each bar has grown since the chart opened: bars start one after another
/// (Monday first) and ease out to full height.</summary>
public static class ChartAnimation
{
    public static readonly TimeSpan Stagger = TimeSpan.FromSeconds(0.07);
    public static readonly TimeSpan GrowTime = TimeSpan.FromSeconds(0.7);
    public static TimeSpan Duration => Stagger * 6 + GrowTime;

    public static bool IsFinished(TimeSpan sinceOpen) => sinceOpen >= Duration;

    /// <summary>0 (not started) to 1 (full height) for bar <paramref name="index"/> (0 = Monday).</summary>
    public static double BarProgress(TimeSpan sinceOpen, int index)
    {
        double t = (sinceOpen - Stagger * index).TotalSeconds / GrowTime.TotalSeconds;
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        double inv = 1 - t;
        return 1 - inv * inv * inv;   // ease-out cubic
    }
}
