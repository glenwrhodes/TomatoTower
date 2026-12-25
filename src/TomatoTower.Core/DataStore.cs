using System.Text.Json;
using System.Text.Json.Serialization;

namespace TomatoTower.Core;

/// <summary>What <see cref="DataStore.Load"/> found. <see cref="Problem"/> is a message for the
/// user if the file could not be used. <see cref="SafeToSave"/> is false when the file exists but
/// could not be read (e.g. locked), so saving would overwrite data that was never loaded.</summary>
public sealed record LoadResult(TaskList Tasks, SessionLog Log, string? Problem = null, bool SafeToSave = true)
{
    public static LoadResult Empty() => new(new TaskList(), new SessionLog());
}

/// <summary>Keeps tasks and finished sessions in one JSON file.
/// Saves are atomic (write a temporary file, then swap it in). A file that can't be understood
/// (corrupt, or written by a newer version) is never overwritten: it is moved aside as
/// <c>data.unreadable-&lt;time&gt;.json</c> and the app starts empty.</summary>
public sealed class DataStore(string path)
{
    public const int FormatVersion = 1;

    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Path { get; } = System.IO.Path.GetFullPath(path);

    /// <summary>%APPDATA%\TomatoTower\data.json</summary>
    public static string DefaultPath { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TomatoTower", "data.json");

    public static bool IsDefaultPath(string path) =>
        string.Equals(System.IO.Path.GetFullPath(path), System.IO.Path.GetFullPath(DefaultPath), StringComparison.OrdinalIgnoreCase);

    public LoadResult Load()
    {
        if (!File.Exists(Path)) return LoadResult.Empty();

        string text;
        try
        {
            text = File.ReadAllText(Path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return LoadResult.Empty() with
            {
                Problem = $"Couldn't read your saved data ({e.Message}). Nothing will be saved until the app is restarted.",
                SafeToSave = false,
            };
        }

        try
        {
            var file = JsonSerializer.Deserialize<FileDto>(text, Json) ?? throw new JsonException("The file is empty.");
            if (file.Version > FormatVersion)
                throw new JsonException($"It was saved by a newer version of Tomato Tower (format {file.Version}).");

            var tasks = TaskList.Restore(
                (file.Tasks ?? []).Select(t => (t.Id, t.Title, t.Done)), file.ActiveTaskId);
            var sessions = (file.Sessions ?? [])
                .Where(s => s.EndUtc >= s.StartUtc && s.FocusMinutes > 0)
                .Select(s => new WorkSession(
                    DateTime.SpecifyKind(s.StartUtc, DateTimeKind.Utc),
                    DateTime.SpecifyKind(s.EndUtc, DateTimeKind.Utc),
                    TimeSpan.FromMinutes(s.FocusMinutes),
                    s.TaskId))
                .OrderBy(s => s.EndUtc);
            return new LoadResult(tasks, new SessionLog(sessions));
        }
        catch (JsonException e)
        {
            string kept = MoveAside();
            return LoadResult.Empty() with
            {
                Problem = $"Your saved data couldn't be read ({e.Message}) so the app started fresh. The old file was kept as {System.IO.Path.GetFileName(kept)}.",
            };
        }
    }

    public void Save(TaskList tasks, SessionLog log)
    {
        var file = new FileDto
        {
            Version = FormatVersion,
            ActiveTaskId = tasks.ActiveId,
            Tasks = tasks.Items.Select(t => new TaskDto { Id = t.Id, Title = t.Title, Done = t.IsDone }).ToList(),
            Sessions = log.Sessions.Select(s => new SessionDto
            {
                StartUtc = s.StartUtc,
                EndUtc = s.EndUtc,
                FocusMinutes = s.Focus.TotalMinutes,
                TaskId = s.TaskId,
            }).ToList(),
        };

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
        string temp = Path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(file, Json));
        File.Move(temp, Path, overwrite: true);
    }

    /// <summary>Saves after every change to the tasks and every finished session. Save failures
    /// (disk full, file locked) go to <paramref name="onError"/> instead of crashing the app.</summary>
    public void KeepSaved(TaskList tasks, SessionLog log, Action<Exception>? onError = null)
    {
        void SaveNow()
        {
            try { Save(tasks, log); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { onError?.Invoke(e); }
        }
        tasks.Changed += (_, _) => SaveNow();
        log.SessionAdded += (_, _) => SaveNow();
    }

    string MoveAside()
    {
        string dir = System.IO.Path.GetDirectoryName(Path)!;
        string name = System.IO.Path.GetFileNameWithoutExtension(Path);
        string target = System.IO.Path.Combine(dir, $"{name}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        for (int n = 2; File.Exists(target); n++)
            target = System.IO.Path.Combine(dir, $"{name}.unreadable-{DateTime.Now:yyyyMMdd-HHmmss}-{n}.json");
        File.Move(Path, target);
        return target;
    }

    sealed class FileDto
    {
        public int Version { get; set; }
        public int? ActiveTaskId { get; set; }
        public List<TaskDto>? Tasks { get; set; }
        public List<SessionDto>? Sessions { get; set; }
    }

    sealed class TaskDto
    {
        public int Id { get; set; }
        public string? Title { get; set; }
        public bool Done { get; set; }
    }

    sealed class SessionDto
    {
        public DateTime StartUtc { get; set; }
        public DateTime EndUtc { get; set; }
        public double FocusMinutes { get; set; }
        public int? TaskId { get; set; }
    }
}
