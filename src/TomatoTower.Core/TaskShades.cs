namespace TomatoTower.Core;

/// <summary>Which of the palette's shades a task's blocks are drawn in. Based only on the task's
/// id, so a task keeps its shade for life and tasks added one after another get different
/// shades; after <see cref="Count"/> tasks the shades repeat. The colours themselves are in the
/// app's theme (one set for the light work screen, a matching set for the red break screens).</summary>
public static class TaskShades
{
    public const int Count = 4;

    /// <summary>Shade index 0..Count-1 for a task, or null for a session with no task.</summary>
    public static int? For(int? taskId) =>
        taskId is int id ? ((id - 1) % Count + Count) % Count : null;
}
