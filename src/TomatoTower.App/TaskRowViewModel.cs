using System.Windows.Input;
using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>One row of the task panel. Rebuilt whenever the task list or the session log changes.</summary>
public sealed class TaskRowViewModel(TaskItem item, int position, bool isActive, int sessionCount,
                                     ICommand select, ICommand toggleDone)
{
    public int Id { get; } = item.Id;

    /// <summary>1-based position in the list (what frame scripts refer to).</summary>
    public int Position { get; } = position;

    public string Title { get; } = item.Title;

    public bool IsDone { get; } = item.IsDone;

    public bool IsActive { get; } = isActive;

    /// <summary>Finished work sessions credited to this task.</summary>
    public int SessionCount { get; } = sessionCount;

    /// <summary>The shade this task's tower blocks are drawn in (see <see cref="TaskShades"/>).</summary>
    public int ShadeIndex { get; } = TaskShades.For(item.Id) ?? 0;

    /// <summary>Makes this the active task, or clears the choice if it already is.</summary>
    public ICommand SelectCommand { get; } = select;

    /// <summary>Ticks the task off, or back on.</summary>
    public ICommand ToggleDoneCommand { get; } = toggleDone;

    public string SelectHint => IsActive ? "Active task (click to clear)" : IsDone ? "Done" : "Make this the active task";

    public string TickHint => IsDone ? "Mark not done" : "Mark done";

    public string SessionHint => SessionCount == 1 ? "1 finished session" : $"{SessionCount} finished sessions";
}
