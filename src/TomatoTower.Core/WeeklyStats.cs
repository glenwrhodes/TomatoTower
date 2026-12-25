namespace TomatoTower.Core;

/// <summary>One day of the week chart: its sessions in the order they finished, as task shades
/// (null for a session with no task). That is the same order the tower stacks them in.</summary>
public sealed record DayColumn(DateOnly Day, IReadOnlyList<int?> Shades)
{
    public int Count => Shades.Count;
}

/// <summary>Monday-to-Sunday totals for the week chart.</summary>
public sealed record Week(DateOnly Monday, IReadOnlyList<DayColumn> Days, TimeSpan TotalFocus)
{
    public DateOnly Sunday => Monday.AddDays(6);
    public int Total => Days.Sum(d => d.Count);
    public int MaxPerDay => Days.Max(d => d.Count);
}

public static class WeeklyStats
{
    /// <summary>The Monday on or before <paramref name="day"/>.</summary>
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>The week (Monday to Sunday) containing <paramref name="day"/>. Each session counts
    /// on the local day it finished, like the tower.</summary>
    public static Week For(IEnumerable<WorkSession> sessions, DateOnly day, TimeZoneInfo zone)
    {
        var monday = WeekStart(day);
        var inWeek = sessions
            .Select(s => (Session: s, Day: SessionLog.DayOf(s.EndUtc, zone)))
            .Where(x => x.Day >= monday && x.Day <= monday.AddDays(6))
            .OrderBy(x => x.Session.EndUtc)
            .ToList();

        var days = Enumerable.Range(0, 7).Select(i =>
        {
            var d = monday.AddDays(i);
            return new DayColumn(d, inWeek.Where(x => x.Day == d).Select(x => TaskShades.For(x.Session.TaskId)).ToList());
        }).ToList();

        var focus = inWeek.Aggregate(TimeSpan.Zero, (sum, x) => sum + x.Session.Focus);
        return new Week(monday, days, focus);
    }
}
