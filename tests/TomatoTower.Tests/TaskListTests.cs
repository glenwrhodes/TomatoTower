using TomatoTower.Core;

namespace TomatoTower.Tests;

public class TaskListTests
{
    [Fact]
    public void Added_tasks_keep_their_order_and_get_increasing_ids()
    {
        var list = new TaskList();
        var a = list.Add("Write the intro")!;
        var b = list.Add("Email Sam")!;
        Assert.Equal(["Write the intro", "Email Sam"], list.Items.Select(t => t.Title));
        Assert.True(b.Id > a.Id);
        Assert.False(a.IsDone);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\r\n")]
    public void Blank_titles_are_refused(string? title)
    {
        var list = new TaskList();
        int changes = 0;
        list.Changed += (_, _) => changes++;
        Assert.Null(list.Add(title));
        Assert.Empty(list.Items);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Titles_are_tidied_and_long_ones_cut_short()
    {
        var list = new TaskList();
        Assert.Equal("Fix the bug", list.Add("  Fix the \n bug  ")!.Title);
        var longOne = list.Add(new string('x', 500))!;
        Assert.Equal(TaskList.MaxTitleLength, longOne.Title.Length);
    }

    [Fact]
    public void The_first_task_becomes_active_and_later_ones_do_not_steal_it()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        list.Add("B");
        Assert.Equal(a.Id, list.ActiveId);
        Assert.Same(a, list.Active);
    }

    [Fact]
    public void Select_changes_the_active_task_and_null_clears_it()
    {
        var list = new TaskList();
        list.Add("A");
        var b = list.Add("B")!;
        Assert.True(list.Select(b.Id));
        Assert.Equal(b.Id, list.ActiveId);
        Assert.True(list.Select(null));
        Assert.Null(list.Active);
    }

    [Fact]
    public void Unknown_or_done_tasks_cannot_be_selected()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        var b = list.Add("B")!;
        list.SetDone(b.Id, true);
        Assert.False(list.Select(b.Id));
        Assert.False(list.Select(999));
        Assert.Equal(a.Id, list.ActiveId);
    }

    [Fact]
    public void Ticking_off_the_active_task_clears_the_active_choice()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        list.Add("B");
        Assert.True(list.SetDone(a.Id, true));
        Assert.True(a.IsDone);
        Assert.Null(list.ActiveId);
    }

    [Fact]
    public void A_done_task_can_be_ticked_back_on_and_selected_again()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        list.SetDone(a.Id, true);
        list.SetDone(a.Id, false);
        Assert.False(a.IsDone);
        Assert.True(list.Select(a.Id));
    }

    [Fact]
    public void When_nothing_is_active_a_new_task_becomes_active()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        list.SetDone(a.Id, true);
        var b = list.Add("B")!;
        Assert.Equal(b.Id, list.ActiveId);
    }

    [Fact]
    public void Changed_fires_only_when_something_changes()
    {
        var list = new TaskList();
        var a = list.Add("A")!;
        int changes = 0;
        list.Changed += (_, _) => changes++;
        list.Select(a.Id);          // already active
        list.SetDone(a.Id, false);  // already not done
        Assert.Equal(0, changes);
        list.SetDone(a.Id, true);
        Assert.Equal(1, changes);
        Assert.False(list.SetDone(999, true));
    }
}
