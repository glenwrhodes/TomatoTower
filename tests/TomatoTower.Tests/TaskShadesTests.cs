using TomatoTower.Core;

namespace TomatoTower.Tests;

public class TaskShadesTests
{
    [Fact]
    public void Sessions_without_a_task_have_no_shade()
    {
        Assert.Null(TaskShades.For(null));
    }

    [Fact]
    public void Tasks_added_one_after_another_get_different_shades_then_repeat()
    {
        var shades = Enumerable.Range(1, TaskShades.Count + 2).Select(id => TaskShades.For(id)).ToList();
        Assert.Equal(Enumerable.Range(0, TaskShades.Count).Cast<int?>(), shades.Take(TaskShades.Count));
        Assert.Equal(shades[0], shades[TaskShades.Count]);
        Assert.Equal(shades[1], shades[TaskShades.Count + 1]);
    }

    [Fact]
    public void A_task_always_gets_the_same_shade_and_it_is_in_range()
    {
        foreach (int id in new[] { 1, 2, 7, 100, 0, -3 })
        {
            Assert.Equal(TaskShades.For(id), TaskShades.For(id));
            Assert.InRange(TaskShades.For(id)!.Value, 0, TaskShades.Count - 1);
        }
    }
}
