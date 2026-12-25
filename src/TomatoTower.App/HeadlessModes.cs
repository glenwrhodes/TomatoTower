using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TomatoTower.App.Views;
using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>--check and --frames. Neither creates a Window, and neither plays sound.
/// Both run on a <see cref="ManualClock"/> in UTC, so their results don't depend on real time
/// or on the machine's time zone.</summary>
static class HeadlessModes
{
    /// <summary>The fixed moment every headless run starts at: a Thursday, so the week chart has
    /// earlier days (Monday to Wednesday) before today.</summary>
    static readonly DateTime TakeStartUtc = new(2026, 1, 8, 9, 0, 0, DateTimeKind.Utc);

    /// <summary>Two manual clocks: <c>clock</c> drives the timer (sped up by --speed), and
    /// <c>animation</c> drives block drops (follows video time, so drops are always visible).
    /// <c>stage</c> is what a frame shows while the mini window is up: the mini view at its
    /// real size, centred on a dark backdrop standing in for the desktop.</summary>
    static (ManualClock clock, ManualClock animation, MainViewModel vm, MainView view, Grid stage, MiniView mini) CreateApp(DataStore? store)
    {
        var clock = new ManualClock(TakeStartUtc);
        var animation = new ManualClock(TakeStartUtc);
        var vm = MainViewModel.Create(clock, animation, TimeZoneInfo.Utc, store);
        var mini = new MiniView { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var stage = new Grid { DataContext = vm, Background = (Brush)Application.Current.FindResource("StageBackdropBrush") };
        stage.Children.Add(mini);
        return (clock, animation, vm, new MainView { DataContext = vm }, stage, mini);
    }

    public static int RunCheck()
    {
        // A throwaway data file: check mode never touches the real one (or any --data file).
        string dataDir = Path.Combine(Path.GetTempPath(), "TomatoTower-check-" + Guid.NewGuid().ToString("N"));
        string dataPath = Path.Combine(dataDir, "data.json");
        try
        {
            var sw = Stopwatch.StartNew();
            var (clock, animation, vm, view, stage, mini) = CreateApp(new DataStore(dataPath));

            void Step(double minutes) { clock.Advance(TimeSpan.FromMinutes(minutes)); vm.Refresh(); }
            void Animate(TimeSpan by) { animation.Advance(by); vm.Refresh(); }
            string Shown() => $"{vm.PhaseLabel} {vm.TimeText} [{vm.ToggleText}] blocks={vm.TodayBlocks}";

            // Drive the timer through the same commands the buttons use.
            Expect(Shown() == "Work 25:00 [Start] blocks=0", $"initial state: {Shown()}");
            int workPixels = RenderAndCheckColours(view, Phase.Work);
            Expect(CountTowerPixels(view) == 0, "the tower should be empty before any session finishes");

            vm.ToggleCommand.Execute(null);
            Step(1);
            Expect(Shown() == "Work 24:00 [Pause] blocks=0", $"after 1 min running: {Shown()}");
            vm.ToggleCommand.Execute(null);
            Step(10);
            Expect(Shown() == "Work 24:00 [Resume] blocks=0", $"after pausing: {Shown()}");
            vm.ToggleCommand.Execute(null);
            Step(24);
            Expect(Shown() == "Break 05:00 [Pause] blocks=1", $"when work runs out: {Shown()}");
            int breakPixels = RenderAndCheckColours(view, Phase.ShortBreak);

            // The new block drops in: hidden at first, then in the air above its resting place,
            // then resting on the ground once the drop is over.
            Expect(vm.IsAnimating && CountTowerPixels(view) == 0, "a new block should start hidden above the tower");
            var restingPlace = view.Tower.SlotRects()[0];
            var restRect = new System.Windows.Rect(restingPlace.X, restingPlace.Y, restingPlace.Width, restingPlace.Height);
            double blockArea = restingPlace.Width * restingPlace.Height;
            Animate(DropAnimation.FallTime / 2);
            int inAir = CountTowerPixels(view), atRest = CountTowerPixels(view, restRect);
            Expect(inAir > blockArea * 0.8 && atRest < blockArea * 0.05,
                   $"mid-fall the block should be in the air: {inAir} px drawn, {atRest} px on its resting place");
            Animate(DropAnimation.Duration);
            atRest = CountTowerPixels(view, restRect);
            Expect(!vm.IsAnimating && atRest > blockArea * 0.9, $"after the drop the block should rest in place ({atRest} px)");
            Step(5);
            Expect(Shown() == "Work 25:00 [Pause] blocks=1", $"when the break runs out: {Shown()}");

            // Breaks 2, 3 and 4 by skipping; the 4th is long. Skipped work adds no blocks.
            for (int i = 0; i < 3; i++)
            {
                vm.SkipCommand.Execute(null);
                if (i < 2) vm.SkipCommand.Execute(null);
            }
            Expect(Shown() == "Long break 15:00 [Pause] blocks=1", $"on the 4th break: {Shown()}");
            int longPixels = RenderAndCheckColours(view, Phase.LongBreak);

            // Two more sessions run out: three blocks, drawn where TowerLayout puts them.
            Step(15);
            Step(25);
            Step(5);
            Step(25);
            Expect(Shown() == "Break 05:00 [Pause] blocks=3", $"after two more sessions: {Shown()}");
            Animate(DropAnimation.Duration);
            int towerPixels = CountTowerPixels(view);
            var expected = view.Tower.SlotRects().Take(3).Sum(b => b.Width * b.Height);
            Expect(view.Tower.SlotRects().Count == 8 && view.Tower.SlotRects()[0].Height >= 60,
                   $"the main tower should be laid out for 8 big blocks (block height {view.Tower.SlotRects()[0].Height:0})");
            Expect(towerPixels > expected * 0.9 && towerPixels < expected * 1.05,
                   $"tower drew {towerPixels} pixels, expected about {expected:0}");

            // Mini mode: the same state in the small card, then back.
            vm.ShowMiniCommand.Execute(null);
            Expect(vm.IsMini, "Mini should switch to the mini window");
            CheckMini(stage, mini, vm, expectedBlocks: 3);
            vm.ShowMainCommand.Execute(null);
            Expect(!vm.IsMini, "the expand button should switch back to the main window");

            // Tasks: blank is ignored, the first becomes active, select / tick behave, and the
            // active row is drawn filled with the ink colour.
            vm.NewTaskTitle = "   ";
            vm.AddTaskCommand.Execute(null);
            Expect(vm.TaskRows.Count == 0 && vm.HasNoTasks, "a blank task should not be added");
            foreach (string title in new[] { "Write the intro", "Email Sam", "Plan the week" })
            {
                vm.NewTaskTitle = title;
                vm.AddTaskCommand.Execute(null);
            }
            string Rows() => string.Join(" | ", vm.TaskRows.Select(r => $"{r.Title}{(r.IsActive ? " *" : "")}{(r.IsDone ? " done" : "")}"));
            Expect(vm.NewTaskTitle == "" && Rows() == "Write the intro * | Email Sam | Plan the week", $"after adding: {Rows()}");
            vm.TaskRows[1].SelectCommand.Execute(null);
            Expect(Rows() == "Write the intro | Email Sam * | Plan the week", $"after selecting row 2: {Rows()}");
            vm.TaskRows[0].ToggleDoneCommand.Execute(null);
            vm.TaskRows[0].SelectCommand.Execute(null);           // a done task can't become active
            Expect(Rows() == "Write the intro done | Email Sam * | Plan the week", $"after ticking row 1: {Rows()}");
            vm.TaskRows[1].ToggleDoneCommand.Execute(null);
            Expect(vm.Tasks.ActiveId is null, $"ticking off the active task should clear it: {Rows()}");
            vm.TaskRows[2].SelectCommand.Execute(null);
            Expect(Rows() == "Write the intro done | Email Sam done | Plan the week *", $"after selecting row 3: {Rows()}");
            int activeRowInk = CheckActiveRow(view, activeIndex: 2);

            // Linking: each finished session is credited to the task active when it ends, counted
            // in that task's row, and drawn in that task's shade (row swatch matches the block).
            Step(5);
            Step(25);
            Expect(vm.Log.Sessions[^1].TaskId == vm.TaskRows[2].Id && vm.TaskRows[2].SessionCount == 1,
                   $"session should be credited to 'Plan the week': task {vm.Log.Sessions[^1].TaskId}, count {vm.TaskRows[2].SessionCount}");
            vm.NewTaskTitle = "Review the draft";
            vm.AddTaskCommand.Execute(null);
            Expect(vm.TaskRows[2].IsActive, "adding a task should not steal the active choice");
            vm.TaskRows[3].SelectCommand.Execute(null);
            Step(5);
            Step(25);
            Expect(vm.Log.Sessions[^1].TaskId == vm.TaskRows[3].Id
                   && vm.TaskRows[3].SessionCount == 1 && vm.TaskRows[2].SessionCount == 1 && vm.TaskRows[0].SessionCount == 0,
                   $"counts after switching tasks: {string.Join(", ", vm.TaskRows.Select(r => r.SessionCount))}");
            Animate(DropAnimation.Duration);
            CheckBlockShades(view, vm);
            CheckSwatch(view, vm, rowIndex: 3);

            // Long task names wrap onto more lines instead of being cut short.
            vm.NewTaskTitle = "Fix the login bug on the settings page before Friday's release";
            vm.AddTaskCommand.Execute(null);
            CheckTitleWraps(view, rowIndex: vm.TaskRows.Count - 1);

            // Saving: everything so far is already in the data file, so starting again from it
            // brings back the same tower (standing still, not dropping) and the same task rows.
            Expect(File.Exists(dataPath) && !DataStore.IsDefaultPath(dataPath), "check should have saved to its own throwaway file");
            var reopened = MainViewModel.Create(new ManualClock(clock.UtcNow), new ManualClock(clock.UtcNow), TimeZoneInfo.Utc,
                                                new DataStore(dataPath));
            string Tower(MainViewModel m) => string.Join(",", m.TowerBlocks.Select(b => b.Shade?.ToString() ?? "-"));
            string TaskState(MainViewModel m) => string.Join(" | ", m.TaskRows.Select(r =>
                $"{r.Title}{(r.IsActive ? " *" : "")}{(r.IsDone ? " done" : "")} x{r.SessionCount}"));
            Expect(reopened.StatusText == "", $"reopening reported a problem: {reopened.StatusText}");
            Expect(Tower(reopened) == Tower(vm) && reopened.TowerBlocks.All(b => b.IsResting) && !reopened.IsAnimating,
                   $"reopened tower {Tower(reopened)} should match {Tower(vm)} and be at rest");
            Expect(TaskState(reopened) == TaskState(vm), $"reopened tasks: {TaskState(reopened)} / expected {TaskState(vm)}");
            Expect(reopened.Log.Sessions.Count == 5, $"reopened log has {reopened.Log.Sessions.Count} sessions, expected 5");

            // Stats: this week's chart; today's bar is today's tower (same shades, same order),
            // and the bars grow in from nothing.
            vm.ShowStatsCommand.Execute(null);
            Expect(vm.IsStats && !vm.IsTimer && vm.IsAnimating && vm.ChartSecondsSinceOpen == 0,
                   $"opening Stats: stats={vm.IsStats} animating={vm.IsAnimating} t={vm.ChartSecondsSinceOpen}");
            var week = vm.StatsWeek ?? throw new CheckFailed("Stats has no week");
            int todayIndex = vm.Today.DayNumber - week.Monday.DayNumber;
            Expect(week.Monday.DayOfWeek == DayOfWeek.Monday && todayIndex == 3, $"week starts {week.Monday}, today is column {todayIndex}");
            Expect(week.Days[todayIndex].Shades.SequenceEqual(vm.TowerBlocks.Select(b => b.Shade)),
                   "today's bar should stack the same shades in the same order as today's tower");
            Expect(week.Total == 5 && vm.StatsSummary.Contains("5 sessions") && vm.StatsSummary.Contains("2 h 5 min"),
                   $"summary: {vm.StatsSummary}");
            Expect(CheckTodaysBar(view, vm, todayIndex) == 0, "bars should start with no height");
            Animate(ChartAnimation.Duration / 2);
            Expect(vm.IsAnimating && vm.ChartSecondsSinceOpen > 0, "bars should still be growing halfway");
            Animate(ChartAnimation.Duration);
            Expect(!vm.IsAnimating && double.IsPositiveInfinity(vm.ChartSecondsSinceOpen), "bars should have finished growing");
            int barSegments = CheckTodaysBar(view, vm, todayIndex);
            Expect(barSegments == 5, $"today's bar shows {barSegments} segments in their shades, expected 5");
            vm.ShowTimerCommand.Execute(null);
            Expect(vm.IsTimer && !vm.IsStats, "Timer should switch back from Stats");

            // Tomorrow the tower starts again from nothing.
            vm.ToggleCommand.Execute(null);
            Step(24 * 60);
            Expect(vm.TodayBlocks == 0 && CountTowerPixels(view) == 0, $"next day: {Shown()}");
            Expect(vm.Log.Sessions.Count == 5, $"log should still hold 5 sessions, has {vm.Log.Sessions.Count}");

            ConsoleOutput.Info($"OK: work -> break -> work, pause, skip and long break all behaved; " +
                               $"blocks drop in and come to rest, 3 finished sessions stacked 3 blocks ({towerPixels} px), " +
                               $"mini window shows time, tiny tower and colours and switches back, " +
                               $"tasks add / select / tick with the active row filled ({activeRowInk} px), " +
                               $"sessions credited to the active task with blocks and swatches in its shade, " +
                               $"tasks and sessions saved and reopened intact (throwaway file, now deleted), " +
                               $"week chart grows in with today's bar matching the tower, " +
                               $"skipped work added none, tower empty next day; " +
                               $"rendered 1280x720 offscreen in each phase colour (digit pixels {workPixels}/{breakPixels}/{longPixels}), " +
                               $"{sw.ElapsedMilliseconds} ms");
            return 0;
        }
        catch (CheckFailed ex)
        {
            ConsoleOutput.Error("check failed: " + ex.Message);
            return 1;
        }
        catch (Exception ex)
        {
            ConsoleOutput.Error("check failed: " + ex);
            return 1;
        }
        finally
        {
            try { if (Directory.Exists(dataDir)) Directory.Delete(dataDir, recursive: true); }
            catch (IOException) { /* a leftover temp folder is harmless */ }
        }
    }

    public static int RunFrames(StartupOptions o)
    {
        try
        {
            // Frames stay in memory unless given --data, and never use the real data file.
            if (o.DataPath is not null && DataStore.IsDefaultPath(o.DataPath))
                throw new ArgumentException("--frames won't use the real data file; give --data a different path");
            var store = o.DataPath is null ? null : new DataStore(o.DataPath);

            Directory.CreateDirectory(o.FramesDir);
            var (clock, animation, vm, view, stage, _) = CreateApp(store);
            if (vm.StatusText != "") throw new InvalidOperationException(vm.StatusText);
            int loadedTasks = vm.Tasks.Items.Count, loadedSessions = vm.Log.Sessions.Count;

            // A take that continues from saved data starts a minute after its last session ended,
            // so the saved sessions are in the past and still count as today.
            var takeStart = TakeStartUtc;
            if (vm.Log.Sessions.Count > 0)
            {
                long lastEnd = vm.Log.Sessions.Max(s => s.EndUtc).Ticks;
                long nextMinute = (lastEnd + TimeSpan.TicksPerMinute - 1) / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute;
                var continueAt = new DateTime(nextMinute, DateTimeKind.Utc).AddMinutes(1);
                if (continueAt > takeStart) takeStart = continueAt;
            }

            var pending = new Queue<Press>(o.Presses);
            foreach (string task in o.Tasks) vm.Tasks.Add(task);
            int demoSessions = o.DemoWeek ? DemoWeek.Fill(vm.Tasks, vm.Log, takeStart, TimeZoneInfo.Utc) : 0;
            int count = Math.Max(1, (int)Math.Round(o.Seconds * o.Fps));

            for (int i = 0; i < count; i++)
            {
                // Each frame's app time comes straight from its index, so there's no drift.
                double videoSeconds = (double)i / o.Fps;
                long appTicks = (long)Math.Round(videoSeconds * o.Speed * TimeSpan.TicksPerSecond);
                clock.Set(takeStart + TimeSpan.FromTicks(appTicks));
                animation.Set(takeStart + TimeSpan.FromTicks((long)Math.Round(videoSeconds * TimeSpan.TicksPerSecond)));
                vm.Refresh();

                while (pending.Count > 0 && pending.Peek().AtSeconds <= videoSeconds + 1e-9)
                    PressButton(vm, pending.Dequeue());

                var bitmap = FrameRenderer.Render(vm.IsMini ? stage : view, o.Width, o.Height);
                FrameRenderer.SavePng(bitmap, Path.Combine(o.FramesDir, $"frame_{i + 1:00000}.png"));
            }

            string data = store is null
                ? (o.DemoWeek ? $"in memory only, with {demoSessions} made-up sessions earlier this week" : "in memory only")
                : $"data {store.Path}: loaded {loadedTasks} tasks / {loadedSessions} sessions, saved {vm.Tasks.Items.Count} / {vm.Log.Sessions.Count}";
            ConsoleOutput.Info($"OK: wrote {count} frames ({o.Width}x{o.Height}, {o.Fps} fps, speed {o.Speed}x) to {o.FramesDir}; " +
                               $"take started {takeStart:HH:mm} UTC, ended on {vm.PhaseLabel} {vm.TimeText} ({vm.Timer.State}); {data}");
            return 0;
        }
        catch (ArgumentException ex)
        {
            ConsoleOutput.Error("frames failed: " + ex.Message);   // a script mistake, not a crash
            return 2;
        }
        catch (Exception ex)
        {
            ConsoleOutput.Error("frames failed: " + ex);
            return 1;
        }
    }

    /// <summary>Renders the view and checks it is drawn in the phase's colours: the page colour
    /// in the corner, and enough ink-coloured pixels inside the time display (the buttons are
    /// left out because they use the same colours). Returns the digit pixel count.</summary>
    static int RenderAndCheckColours(MainView view, Phase phase)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var page = ((SolidColorBrush)view.FindResource($"{phase}PageBrush")).Color;
        var ink = ((SolidColorBrush)view.FindResource($"{phase}InkBrush")).Color;

        int cornerPixels = CountPixelsNear(bitmap, page, tolerance: 4, new System.Windows.Rect(0, 0, 8, 8));
        Expect(cornerPixels == 64, $"{phase}: background is not the {phase} page colour");

        var digitsArea = view.TimeDisplay.TransformToAncestor(view)
            .TransformBounds(new System.Windows.Rect(view.TimeDisplay.RenderSize));
        int digitPixels = CountPixelsNear(bitmap, ink, tolerance: 24, digitsArea);
        Expect(digitPixels >= 2000, $"{phase}: only {digitPixels} ink-coloured pixels in the time display");
        return digitPixels;
    }

    /// <summary>Renders the view and counts pixels that differ from the page colour (i.e. are
    /// covered by blocks) inside <paramref name="within"/>, given in the tower's own coordinates;
    /// the whole tower area if omitted.</summary>
    static int CountTowerPixels(MainView view, System.Windows.Rect? within = null)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var page = ((SolidColorBrush)view.Background).Color;
        var area = view.Tower.TransformToAncestor(view)
            .TransformBounds(within ?? new System.Windows.Rect(view.Tower.RenderSize));
        // Generous tolerance: the faint outlines of empty slots (20% ink) count as background,
        // while real blocks (even faded no-task ones at 45%) do not.
        return CountPixelsInArea(bitmap, area) - CountPixelsNear(bitmap, page, tolerance: 45, area);
    }

    static int CountPixelsInArea(BitmapSource bitmap, System.Windows.Rect area)
    {
        int x0 = Math.Max(0, (int)area.Left), x1 = Math.Min(bitmap.PixelWidth, (int)Math.Ceiling(area.Right));
        int y0 = Math.Max(0, (int)area.Top), y1 = Math.Min(bitmap.PixelHeight, (int)Math.Ceiling(area.Bottom));
        return Math.Max(0, x1 - x0) * Math.Max(0, y1 - y0);
    }

    /// <summary>Renders the mini stage and checks the card: backdrop round it, card in the page
    /// colour, digits in the ink colour, and the tiny tower covering about the expected area.</summary>
    static void CheckMini(Grid stage, MiniView mini, MainViewModel vm, int expectedBlocks)
    {
        var bitmap = FrameRenderer.Render(stage, 1280, 720);
        var backdrop = ((SolidColorBrush)stage.Background).Color;
        var page = ((SolidColorBrush)mini.Card.Background).Color;
        var ink = ((SolidColorBrush)mini.Foreground).Color;

        Expect(CountPixelsNear(bitmap, backdrop, 4, new Rect(0, 0, 8, 8)) == 64, "mini: the backdrop is missing");
        var card = BoundsIn(mini.Card, stage);
        Expect(Math.Abs(card.Width - 320) < 1 && Math.Abs(card.Height - 104) < 1, $"mini: card is {card.Width}x{card.Height}, expected 320x104");
        Expect(Math.Abs(card.X + card.Width / 2 - 640) < 1 && Math.Abs(card.Y + card.Height / 2 - 360) < 1, "mini: card is not centred");
        Expect(CountPixelsNear(bitmap, page, 4, new Rect(card.X + 4, card.Y + 46, 6, 12)) == 72, "mini: card is not in the page colour");

        int digits = CountPixelsNear(bitmap, ink, 24, BoundsIn(mini.TimeDisplay, stage));
        Expect(digits >= 400, $"mini: only {digits} ink pixels in the time");

        var towerArea = BoundsIn(mini.Tower, stage);
        int towerPixels = CountPixelsInArea(bitmap, towerArea) - CountPixelsNear(bitmap, page, 6, towerArea);
        double expected = mini.Tower.SlotRects().Take(expectedBlocks).Sum(b => b.Width * b.Height);
        Expect(towerPixels > expected * 0.7 && towerPixels < expected * 1.3,
               $"mini: tiny tower drew {towerPixels} px, expected about {expected:0}");
        Expect(vm.TimeText.Length == 5, "mini: time text missing");
    }

    /// <summary>Renders the main view and checks the active task's row is filled with the ink
    /// colour and the other rows are not. Returns the active row's ink pixel count.</summary>
    static int CheckActiveRow(MainView view, int activeIndex)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var ink = ((SolidColorBrush)view.Foreground).Color;
        int count = view.TaskItems.Items.Count;
        int activeInk = 0;
        for (int i = 0; i < count; i++)
        {
            var row = (FrameworkElement)view.TaskItems.ItemContainerGenerator.ContainerFromIndex(i);
            var area = BoundsIn(row, view);
            int inkPixels = CountPixelsNear(bitmap, ink, 6, area);
            double share = inkPixels / Math.Max(1, area.Width * area.Height);
            if (i == activeIndex)
            {
                Expect(share > 0.6, $"tasks: the active row is only {share:P0} ink-filled");
                activeInk = inkPixels;
            }
            else
            {
                Expect(share < 0.25, $"tasks: row {i + 1} is {share:P0} ink-filled but isn't active");
            }
        }
        return activeInk;
    }

    /// <summary>Renders the main view and checks the middle of every tower block is drawn in its
    /// task's shade for the current screen, or in faded ink for a session that had no task.</summary>
    static void CheckBlockShades(MainView view, MainViewModel vm)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var page = ((SolidColorBrush)view.Background).Color;
        var ink = ((SolidColorBrush)view.Foreground).Color;
        var origin = BoundsIn(view.Tower, view).TopLeft;
        var layout = view.Tower.SlotRects().Take(vm.TowerBlocks.Count).ToList();
        for (int i = 0; i < layout.Count; i++)
        {
            var shade = vm.TowerBlocks[i].Shade;
            var expected = shade is int s ? ((SolidColorBrush)ShadePalette.For(vm.Phase, s)).Color : Mix(ink, page, 0.45);
            var b = layout[i];
            var middle = new Rect(origin.X + b.X + b.Width / 2 - 4, origin.Y + b.Y + b.Height / 2 - 4, 8, 8);
            int matching = CountPixelsNear(bitmap, expected, 10, middle), sampled = CountPixelsInArea(bitmap, middle);
            Expect(matching == sampled, $"tower: block {i + 1} (shade {shade?.ToString() ?? "none"}) is not drawn in its colour: " +
                                        $"expected {expected}, centre is {PixelAt(bitmap, middle.X + 4, middle.Y + 4)}, {matching}/{sampled} match");
        }
    }

    /// <summary>Renders the main view and counts how many of today's bar segments are drawn in
    /// their task's shade (faded ink for no task), sampling the middle of each segment.</summary>
    static int CheckTodaysBar(MainView view, MainViewModel vm, int todayIndex)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var page = ((SolidColorBrush)view.Background).Color;
        var ink = ((SolidColorBrush)view.Foreground).Color;
        var chart = view.Chart;
        var geo = chart.Geometry ?? throw new CheckFailed("the chart has no data");
        var plot = chart.PlotArea;
        var origin = BoundsIn(chart, view).TopLeft;
        var day = vm.StatsWeek!.Days[todayIndex];
        int shown = 0;
        for (int j = 0; j < day.Count; j++)
        {
            var s = geo.Bars[todayIndex].Segments[j];
            var expected = day.Shades[j] is int k ? ((SolidColorBrush)ShadePalette.For(vm.Phase, k)).Color : Mix(ink, page, 0.45);
            var middle = new Rect(origin.X + plot.X + s.X + s.Width / 2 - 4, origin.Y + plot.Y + s.Y + s.Height / 2 - 4, 8, 8);
            if (CountPixelsNear(bitmap, expected, 10, middle) == CountPixelsInArea(bitmap, middle)) shown++;
        }
        return shown;
    }

    /// <summary>Checks a long task title is shown in full: wrapped onto several lines, not trimmed.</summary>
    static void CheckTitleWraps(MainView view, int rowIndex)
    {
        FrameRenderer.Render(view, 1280, 720);
        var container = (ContentPresenter)view.TaskItems.ItemContainerGenerator.ContainerFromIndex(rowIndex);
        var title = (TextBlock)container.ContentTemplate.FindName("Title", container);
        Expect(title.TextTrimming == TextTrimming.None && title.TextWrapping == TextWrapping.Wrap,
               "tasks: titles should wrap, not be trimmed");
        Expect(title.ActualHeight >= 2 * title.LineHeight - 0.5,
               $"tasks: a long title should wrap onto more lines (height {title.ActualHeight:0})");
        Expect(BoundsIn(title, view).Right <= 340, "tasks: a long title should stay inside the task panel");
    }

    /// <summary>Checks a task row's swatch shows the same shade its blocks use.</summary>
    static void CheckSwatch(MainView view, MainViewModel vm, int rowIndex)
    {
        var bitmap = FrameRenderer.Render(view, 1280, 720);
        var container = (ContentPresenter)view.TaskItems.ItemContainerGenerator.ContainerFromIndex(rowIndex);
        var swatch = (FrameworkElement)container.ContentTemplate.FindName("Swatch", container);
        var area = BoundsIn(swatch, view);
        var inner = new Rect(area.X + 4, area.Y + 3, area.Width - 8, area.Height - 6);
        var expected = ((SolidColorBrush)ShadePalette.For(vm.Phase, vm.TaskRows[rowIndex].ShadeIndex)).Color;
        int matching = CountPixelsNear(bitmap, expected, 10, inner);
        Expect(matching >= inner.Width * inner.Height * 0.9, $"tasks: row {rowIndex + 1}'s swatch is not in its shade");
    }

    static Color PixelAt(BitmapSource bitmap, double x, double y)
    {
        var px = new byte[4];
        bitmap.CopyPixels(new Int32Rect((int)x, (int)y, 1, 1), px, 4, 0);
        return Color.FromRgb(px[2], px[1], px[0]);
    }

    static Color Mix(Color top, Color under, double topOpacity) => Color.FromRgb(
        (byte)Math.Round(top.R * topOpacity + under.R * (1 - topOpacity)),
        (byte)Math.Round(top.G * topOpacity + under.G * (1 - topOpacity)),
        (byte)Math.Round(top.B * topOpacity + under.B * (1 - topOpacity)));

    static Rect BoundsIn(FrameworkElement element, Visual root) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    /// <summary>Presses go through the same commands as the buttons, and adding a task goes
    /// through the add box. Start, Pause, select, done and undone only press when the button
    /// would actually do that (e.g. select doesn't click an already-active row, which would
    /// clear it), so a script can't flip a state by accident.</summary>
    static void PressButton(MainViewModel vm, Press press)
    {
        switch (press.Action)
        {
            case PressAction.Skip: vm.SkipCommand.Execute(null); return;
            case PressAction.Mini: vm.ShowMiniCommand.Execute(null); return;
            case PressAction.Main: vm.ShowMainCommand.Execute(null); return;
            case PressAction.Stats: vm.ShowStatsCommand.Execute(null); return;
            case PressAction.Timer: vm.ShowTimerCommand.Execute(null); return;
            case PressAction.Add:
                vm.NewTaskTitle = press.Argument!;
                vm.AddTaskCommand.Execute(null);
                return;
            case PressAction.Select or PressAction.Done or PressAction.Undone:
                if (press.Row > vm.TaskRows.Count)
                    throw new ArgumentException(
                        $"--press {press.AtSeconds}:{press.Action.ToString().ToLowerInvariant()}:{press.Row}: " +
                        $"there are only {vm.TaskRows.Count} tasks at that point");
                var row = vm.TaskRows[press.Row - 1];
                if (press.Action == PressAction.Select && !row.IsActive && !row.IsDone) row.SelectCommand.Execute(null);
                if (press.Action == PressAction.Done && !row.IsDone) row.ToggleDoneCommand.Execute(null);
                if (press.Action == PressAction.Undone && row.IsDone) row.ToggleDoneCommand.Execute(null);
                return;
        }
        bool running = vm.Timer.IsRunning;
        if (press.Action == PressAction.Toggle
            || (press.Action == PressAction.Start && !running)
            || (press.Action == PressAction.Pause && running))
            vm.ToggleCommand.Execute(null);
    }

    sealed class CheckFailed(string message) : Exception(message);

    static void Expect(bool condition, string failure)
    {
        if (!condition) throw new CheckFailed(failure);
    }

    /// <summary>Counts pixels close to <paramref name="target"/> inside <paramref name="area"/>
    /// (given in layout units; check mode renders at 1:1, so units are pixels).</summary>
    static int CountPixelsNear(BitmapSource bitmap, Color target, int tolerance, System.Windows.Rect area)
    {
        int stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        int x0 = Math.Max(0, (int)area.Left), x1 = Math.Min(bitmap.PixelWidth, (int)Math.Ceiling(area.Right));
        int y0 = Math.Max(0, (int)area.Top), y1 = Math.Min(bitmap.PixelHeight, (int)Math.Ceiling(area.Bottom));
        int count = 0;
        for (int y = y0; y < y1; y++)
        for (int x = x0; x < x1; x++)
        {
            int p = y * stride + x * 4; // BGRA
            if (Math.Abs(pixels[p] - target.B) <= tolerance &&
                Math.Abs(pixels[p + 1] - target.G) <= tolerance &&
                Math.Abs(pixels[p + 2] - target.R) <= tolerance)
                count++;
        }
        return count;
    }
}
