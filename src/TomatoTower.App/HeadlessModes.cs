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
        var vm = new MainViewModel(new PomodoroTimer(clock, PomodoroTimer.DefaultWorkLength));
        return (clock, vm, new MainView { DataContext = vm });
    }

    public static int RunCheck()
    {
        try
        {
            var sw = Stopwatch.StartNew();
            var (clock, vm, view) = CreateApp();

            // Drive the timer through the same command the button uses.
            Expect(vm.TimeText == "25:00" && vm.ToggleText == "Start", $"initial state {vm.TimeText} / {vm.ToggleText}");
            vm.ToggleCommand.Execute(null);
            clock.Advance(TimeSpan.FromMinutes(1));
            vm.Refresh();
            Expect(vm.TimeText == "24:00" && vm.ToggleText == "Pause", $"after 1 min running: {vm.TimeText} / {vm.ToggleText}");
            vm.ToggleCommand.Execute(null);
            clock.Advance(TimeSpan.FromMinutes(10));
            vm.Refresh();
            Expect(vm.TimeText == "24:00" && vm.ToggleText == "Resume", $"after pausing: {vm.TimeText} / {vm.ToggleText}");
            vm.ToggleCommand.Execute(null);
            clock.Advance(TimeSpan.FromMinutes(24));
            vm.Refresh();
            Expect(vm.TimeText == "00:00" && vm.Timer.State == TimerState.Finished, $"at the end: {vm.TimeText} / {vm.Timer.State}");

            var bitmap = FrameRenderer.Render(view, 1280, 720);

            // The timer digits are drawn in the theme's tomato red. Count only inside the time
            // display (the Start button is tomato too): if the theme failed to load or the text
            // did not render, there will be (almost) no pixels of that colour there.
            var tomato = (Color)view.FindResource("TomatoColor");
            var digitsArea = view.TimeDisplay.TransformToAncestor(view)
                .TransformBounds(new System.Windows.Rect(view.TimeDisplay.RenderSize));
            int timerPixels = CountPixelsNear(bitmap, tomato, tolerance: 24, digitsArea);
            Expect(timerPixels >= 2000, $"only {timerPixels} timer-coloured pixels in the time display");

            ConsoleOutput.Info($"OK: timer ran, paused and finished; rendered 1280x720 offscreen, {timerPixels} timer pixels, {sw.ElapsedMilliseconds} ms");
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
                               $"timer ended at {vm.TimeText} ({vm.Timer.State})");
            return 0;
        }
        catch (Exception ex)
        {
            ConsoleOutput.Error("frames failed: " + ex);
            return 1;
        }
    }

    /// <summary>Presses go through the button's command. Start and Pause only press when
    /// the button would actually do that, so a script can't flip the state by accident.</summary>
    static void PressButton(MainViewModel vm, PressAction action)
    {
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
