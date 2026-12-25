using System.Text.RegularExpressions;

namespace TomatoTower.Core;

public sealed class TaskItem
{
    internal TaskItem(int id, string title)
    {
        Id = id;
        Title = title;
    }

    public int Id { get; }
    public string Title { get; }
    public bool IsDone { get; internal set; }
}

/// <summary>The to-do list, in the order tasks were added, with at most one active task (the
/// one being worked on). Rules: a done task can't be active, so ticking off the active task
/// clears the active choice; and when nothing is active, a newly added task becomes active.</summary>
public sealed partial class TaskList
{
    public const int MaxTitleLength = 120;

    readonly List<TaskItem> _items = [];
    int _nextId = 1;

    public IReadOnlyList<TaskItem> Items => _items;

    public int? ActiveId { get; private set; }

    public TaskItem? Active => ActiveId is int id ? Find(id) : null;

    /// <summary>Raised after any change to the tasks or the active choice.</summary>
    public event EventHandler? Changed;

    public TaskItem? Find(int id) => _items.FirstOrDefault(t => t.Id == id);

    /// <summary>Rebuilds a list from saved tasks, without raising <see cref="Changed"/>. Tasks with
    /// a blank title, a non-positive id or a repeated id are dropped. The active choice is kept
    /// only if it names an open task. New tasks get ids after the highest one restored, so a
    /// task's id (and with it its shade) is never reused.</summary>
    public static TaskList Restore(IEnumerable<(int Id, string? Title, bool Done)> saved, int? activeId)
    {
        var list = new TaskList();
        foreach (var (id, title, done) in saved)
        {
            string? clean = Clean(title);
            if (clean is null || id <= 0 || list.Find(id) is not null) continue;
            list._items.Add(new TaskItem(id, clean) { IsDone = done });
            list._nextId = Math.Max(list._nextId, id + 1);
        }
        if (activeId is int a && list.Find(a) is { IsDone: false }) list.ActiveId = a;
        return list;
    }

    /// <summary>Adds a task. The title is trimmed, runs of whitespace become one space, and it is
    /// cut to <see cref="MaxTitleLength"/>. Returns null (and adds nothing) if the title is blank.</summary>
    public TaskItem? Add(string? title)
    {
        string? clean = Clean(title);
        if (clean is null) return null;
        var item = new TaskItem(_nextId++, clean);
        _items.Add(item);
        ActiveId ??= item.Id;
        Changed?.Invoke(this, EventArgs.Empty);
        return item;
    }

    /// <summary>Makes a task active, or clears the active choice with null. Returns false (and
    /// changes nothing) for an unknown or done task.</summary>
    public bool Select(int? id)
    {
        if (id is int value)
        {
            var item = Find(value);
            if (item is null || item.IsDone) return false;
        }
        if (ActiveId == id) return true;
        ActiveId = id;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Ticks a task off, or back on. Ticking off the active task clears the active choice.
    /// Returns false for an unknown task.</summary>
    public bool SetDone(int id, bool done)
    {
        var item = Find(id);
        if (item is null) return false;
        if (item.IsDone == done) return true;
        item.IsDone = done;
        if (done && ActiveId == id) ActiveId = null;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    static string? Clean(string? title)
    {
        if (title is null) return null;
        string clean = Whitespace().Replace(title, " ").Trim();
        if (clean.Length == 0) return null;
        return clean.Length <= MaxTitleLength ? clean : clean[..MaxTitleLength].TrimEnd();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
