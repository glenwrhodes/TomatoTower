namespace TomatoTower.Core;

/// <summary>A work session that ran all the way out. <see cref="Focus"/> is the work length;
/// the span from start to end can be longer if the session was paused.</summary>
public sealed record WorkSession(DateTime StartUtc, DateTime EndUtc, TimeSpan Focus);

/// <summary>Every finished work session. Each one is a block in the tower for the day it ended on.</summary>
public sealed class SessionLog
{
    readonly List<WorkSession> _sessions = [];

    public IReadOnlyList<WorkSession> Sessions => _sessions;

    public event EventHandler<WorkSession>? SessionAdded;

    public void Add(WorkSession session)
    {
        _sessions.Add(session);
        SessionAdded?.Invoke(this, session);
    }

    /// <summary>Records each work session the timer runs out. Skipped sessions and breaks are ignored.</summary>
    public void Track(PomodoroTimer timer)
    {
        timer.PhaseCompleted += (_, e) =>
        {
            if (e.Phase == Phase.Work && !e.Skipped)
                Add(new WorkSession(e.StartedUtc, e.EndedUtc, timer.Settings.Work));
        };
    }

    /// <summary>The calendar day a moment falls on in the given time zone.</summary>
    public static DateOnly DayOf(DateTime utc, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));

    /// <summary>Sessions that ended on <paramref name="day"/> (local to <paramref name="zone"/>).
    /// A session that runs over midnight belongs to the day it finished.</summary>
    public IReadOnlyList<WorkSession> OnDay(DateOnly day, TimeZoneInfo zone) =>
        _sessions.Where(s => DayOf(s.EndUtc, zone) == day).ToList();
}
