using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>Made-up sessions for --demo-week: this week's days before today get a fixed,
/// varied number of sessions (in memory only), spread over the tasks so every bar shows several
/// shades. Today and later days are left alone, so today's bar is whatever really happens.</summary>
static class DemoWeek
{
    /// <summary>Sessions per weekday, Monday first.</summary>
    static readonly int[] PerDay = [4, 7, 3, 6, 5, 2, 3];

    static readonly string[] DemoTasks = ["Write the intro", "Email Sam", "Plan the week"];

    /// <returns>How many sessions were made up.</returns>
    public static int Fill(TaskList tasks, SessionLog log, DateTime nowUtc, TimeZoneInfo zone)
    {
        if (tasks.Items.Count == 0)
            foreach (string title in DemoTasks) tasks.Add(title);
        var ids = tasks.Items.Select(t => t.Id).ToList();

        var today = SessionLog.DayOf(nowUtc, zone);
        var monday = WeeklyStats.WeekStart(today);
        int made = 0;
        for (var day = monday; day < today; day = day.AddDays(1))
        {
            int index = day.DayNumber - monday.DayNumber;
            for (int j = 0; j < PerDay[index]; j++)
            {
                // From 09:00 local, one session every half hour; tasks come in pairs, shifting by day.
                var startLocal = day.ToDateTime(new TimeOnly(9, 0)).AddMinutes(30 * j);
                var start = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(startLocal, DateTimeKind.Unspecified), zone);
                int taskId = ids[(j / 2 + index) % ids.Count];
                log.Add(new WorkSession(start, start.AddMinutes(25), TimeSpan.FromMinutes(25), taskId));
                made++;
            }
        }
        return made;
    }
}
