using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TomatoTower.App.Views;
using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>--check and --frames. Neither creates a Window, and neither plays sound.
/// Both run on a <see cref="ManualClock"/>, so their results don't depend on real time.</summary>
static class HeadlessModes
{
    /// <summary>The fixed moment every headless run starts at.</summary>
    static readonly DateTime TakeStartUtc = new(2026, 1, 5, 9, 0, 0, DateTimeKind.Utc);

    static (ManualClock clock, MainViewModel vm, MainView view) CreateApp()
    {
        var clock = new ManualClock(TakeStartUtc);
        var vm = new MainViewModel(new PomodoroTimer(clock));
        return (clock, vm, new MainView { DataContext = vm });
    }

    public static int RunCheck()
    {
        try
        {
            var sw = Stopwatch.StartNew();
            var (clock, vm, view) = CreateApp();

            void Step(double minutes) { clock.Advance(TimeSpan.FromMinutes(minutes)); vm.Refresh(); }
            string Shown() => $"{vm.PhaseLabel} {vm.TimeText} [{vm.ToggleText}]";

            // Drive the timer through the same commands the buttons use.
            Expect(Shown() == "Work 25:00 [Start]", $"initial state: {Shown()}");
            int workPixels = RenderAndCheckColours(view, Phase.Work);

            vm.ToggleCommand.Execute(null);
            Step(1);
            Expect(Shown() == "Work 24:00 [Pause]", $"after 1 min running: {Shown()}");
            vm.ToggleCommand.Execute(null);
            Step(10);
            Expect(Shown() == "Work 24:00 [Resume]", $"after pausing: {Shown()}");
            vm.ToggleCommand.Execute(null);
            Step(24);
            Expect(Shown() == "Break 05:00 [Pause]", $"when work runs out: {Shown()}");
            int breakPixels = RenderAndCheckColours(view, Phase.ShortBreak);
            Step(5);
            Expect(Shown() == "Work 25:00 [Pause]", $"when the break runs out: {Shown()}");

            // Breaks 2, 3 and 4 by skipping; the 4th is long.
            for (int i = 0; i < 3; i++)
            {
                vm.SkipCommand.Execute(null);
                if (i < 2) vm.SkipCommand.Execute(null);
            }
            Expect(Shown() == "Long break 15:00 [Pause]", $"on the 4th break: {Shown()}");
            int longPixels = RenderAndCheckColours(view, Phase.LongBreak);

            ConsoleOutput.Info($"OK: work -> break -> work, pause, skip and long break all behaved; " +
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
    }

    public static int RunFrames(StartupOptions o)
    {
        try
        {
            Directory.CreateDirectory(o.FramesDir);
            var (clock, vm, view) = CreateApp();
            var pending = new Queue<Press>(o.Presses);
            int count = Math.Max(1, (int)Math.Round(o.Seconds * o.Fps));

            for (int i = 0; i < count; i++)
            {
                // Each frame's app time comes straight from its index, so there's no drift.
                double videoSeconds = (double)i / o.Fps;
                long appTicks = (long)Math.Round(videoSeconds * o.Speed * TimeSpan.TicksPerSecond);
                clock.Set(TakeStartUtc + TimeSpan.FromTicks(appTicks));
                vm.Refresh();

                while (pending.Count > 0 && pending.Peek().AtSeconds <= videoSeconds + 1e-9)
                    PressButton(vm, pending.Dequeue().Action);

                var bitmap = FrameRenderer.Render(view, o.Width, o.Height);
                FrameRenderer.SavePng(bitmap, Path.Combine(o.FramesDir, $"frame_{i + 1:00000}.png"));
            }

            ConsoleOutput.Info($"OK: wrote {count} frames ({o.Width}x{o.Height}, {o.Fps} fps, speed {o.Speed}x) to {o.FramesDir}; " +
                               $"ended on {vm.PhaseLabel} {vm.TimeText} ({vm.Timer.State})");
            return 0;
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

    /// <summary>Presses go through the buttons' commands. Start and Pause only press when
    /// the button would actually do that, so a script can't flip the state by accident.</summary>
    static void PressButton(MainViewModel vm, PressAction action)
    {
        if (action == PressAction.Skip) { vm.SkipCommand.Execute(null); return; }
        bool running = vm.Timer.IsRunning;
        if (action == PressAction.Toggle
            || (action == PressAction.Start && !running)
            || (action == PressAction.Pause && running))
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
