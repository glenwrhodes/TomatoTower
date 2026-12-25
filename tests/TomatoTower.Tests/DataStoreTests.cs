using TomatoTower.Core;

namespace TomatoTower.Tests;

public sealed class DataStoreTests : IDisposable
{
    static readonly DateTime T0 = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);
    readonly string _dir = Path.Combine(Path.GetTempPath(), "TomatoTower-tests-" + Guid.NewGuid().ToString("N"));
    string DataPath => Path.Combine(_dir, "data.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    static TimeSpan Min(double m) => TimeSpan.FromMinutes(m);

    [Fact]
    public void A_missing_file_loads_as_empty_without_a_problem()
    {
        var result = new DataStore(DataPath).Load();
        Assert.Empty(result.Tasks.Items);
        Assert.Empty(result.Log.Sessions);
        Assert.Null(result.Problem);
        Assert.True(result.SafeToSave);
    }

    [Fact]
    public void Tasks_and_sessions_round_trip()
    {
        var tasks = new TaskList();
        var intro = tasks.Add("Write the intro")!;
        var email = tasks.Add("Email Sam")!;
        tasks.Add("Plan the week");
        tasks.SetDone(intro.Id, true);
        tasks.Select(email.Id);
        var log = new SessionLog();
        log.Add(new WorkSession(T0, T0 + Min(25), Min(25), intro.Id));
        log.Add(new WorkSession(T0 + Min(30), T0 + Min(70), Min(25), email.Id)); // paused for 15 min
        log.Add(new WorkSession(T0 + Min(80), T0 + Min(105), Min(25)));         // no task

        new DataStore(DataPath).Save(tasks, log);
        var loaded = new DataStore(DataPath).Load();

        Assert.Null(loaded.Problem);
        Assert.Equal(tasks.Items.Select(t => (t.Id, t.Title, t.IsDone)), loaded.Tasks.Items.Select(t => (t.Id, t.Title, t.IsDone)));
        Assert.Equal(email.Id, loaded.Tasks.ActiveId);
        Assert.Equal(log.Sessions, loaded.Log.Sessions);
        Assert.All(loaded.Log.Sessions, s => Assert.Equal(DateTimeKind.Utc, s.EndUtc.Kind));
    }

    [Fact]
    public void Save_creates_the_folder_and_leaves_no_temporary_file()
    {
        new DataStore(DataPath).Save(new TaskList(), new SessionLog());
        Assert.True(File.Exists(DataPath));
        Assert.Equal(["data.json"], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public void New_tasks_after_loading_get_fresh_ids()
    {
        var tasks = new TaskList();
        tasks.Add("A");
        tasks.Add("B");
        new DataStore(DataPath).Save(tasks, new SessionLog());

        var loaded = new DataStore(DataPath).Load().Tasks;
        var c = loaded.Add("C")!;
        Assert.Equal(3, c.Id);
    }

    [Fact]
    public void Loading_raises_no_events_so_saved_blocks_do_not_drop_again()
    {
        var log = new SessionLog();
        log.Add(new WorkSession(T0, T0 + Min(25), Min(25)));
        new DataStore(DataPath).Save(new TaskList(), log);

        var loaded = new DataStore(DataPath).Load();
        int added = 0;
        loaded.Log.SessionAdded += (_, _) => added++;
        Assert.Single(loaded.Log.Sessions);
        Assert.Equal(0, added);
    }

    [Theory]
    [InlineData("{ this is not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("""{ "version": 99, "tasks": [] }""")]
    public void An_unreadable_file_is_kept_aside_not_overwritten(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(DataPath, content);

        var result = new DataStore(DataPath).Load();

        Assert.NotNull(result.Problem);
        Assert.True(result.SafeToSave);
        Assert.Empty(result.Tasks.Items);
        Assert.False(File.Exists(DataPath));
        string kept = Assert.Single(Directory.GetFiles(_dir, "data.unreadable-*.json"));
        Assert.Equal(content, File.ReadAllText(kept));
        Assert.Contains(Path.GetFileName(kept), result.Problem);
    }

    [Fact]
    public void A_file_that_cannot_be_opened_is_not_saved_over()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(DataPath, "{}");
        using var lockIt = new FileStream(DataPath, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = new DataStore(DataPath).Load();

        Assert.NotNull(result.Problem);
        Assert.False(result.SafeToSave);
    }

    [Fact]
    public void Bad_entries_are_dropped_and_an_active_task_must_be_open()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(DataPath, """
        {
          "version": 1,
          "activeTaskId": 2,
          "tasks": [
            { "id": 1, "title": "Keep me", "done": false },
            { "id": 2, "title": "Done already", "done": true },
            { "id": 2, "title": "Repeated id", "done": false },
            { "id": 3, "title": "   ", "done": false },
            { "id": 0, "title": "Bad id", "done": false }
          ],
          "sessions": [
            { "startUtc": "2026-12-25T09:00:00Z", "endUtc": "2026-12-25T09:25:00Z", "focusMinutes": 25, "taskId": 1 },
            { "startUtc": "2026-12-25T10:00:00Z", "endUtc": "2026-12-25T09:00:00Z", "focusMinutes": 25 },
            { "startUtc": "2026-12-25T11:00:00Z", "endUtc": "2026-12-25T11:25:00Z", "focusMinutes": 0 }
          ]
        }
        """);

        var result = new DataStore(DataPath).Load();

        Assert.Null(result.Problem);
        Assert.Equal(["Keep me", "Done already"], result.Tasks.Items.Select(t => t.Title));
        Assert.Null(result.Tasks.ActiveId);
        var s = Assert.Single(result.Log.Sessions);
        Assert.Equal(1, s.TaskId);
    }

    [Fact]
    public void KeepSaved_writes_after_every_change()
    {
        var store = new DataStore(DataPath);
        var tasks = new TaskList();
        var log = new SessionLog();
        store.KeepSaved(tasks, log);

        tasks.Add("Write the intro");
        Assert.Single(store.Load().Tasks.Items);

        log.Add(new WorkSession(T0, T0 + Min(25), Min(25), 1));
        Assert.Equal(1, store.Load().Log.CountFor(1));
    }

    [Fact]
    public void Only_the_real_file_counts_as_the_default_path()
    {
        Assert.True(DataStore.IsDefaultPath(DataStore.DefaultPath));
        Assert.True(DataStore.IsDefaultPath(DataStore.DefaultPath.ToUpperInvariant()));
        Assert.False(DataStore.IsDefaultPath(DataPath));
        Assert.EndsWith(Path.Combine("TomatoTower", "data.json"), DataStore.DefaultPath);
    }
}
