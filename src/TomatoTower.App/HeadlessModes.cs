using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TomatoTower.App.Views;

namespace TomatoTower.App;

/// <summary>--check and --frames. Neither creates a Window, and neither plays sound.</summary>
static class HeadlessModes
{
    static MainView CreateView() => new() { DataContext = new MainViewModel() };

    public static int RunCheck()
    {
        try
        {
            var sw = Stopwatch.StartNew();
            var view = CreateView();
            var bitmap = FrameRenderer.Render(view, 1280, 720);

            // The timer digits are drawn in the theme's tomato red. If the theme failed to load
            // or the text did not render, there will be (almost) no pixels of that colour.
            var tomato = (Color)view.FindResource("TomatoColor");
            int timerPixels = CountPixelsNear(bitmap, tomato, tolerance: 24);
            if (timerPixels < 2000)
            {
                ConsoleOutput.Error($"check failed: only {timerPixels} timer-coloured pixels rendered");
                return 1;
            }

            ConsoleOutput.Info($"OK: rendered 1280x720 offscreen, {timerPixels} timer pixels, {sw.ElapsedMilliseconds} ms");
            return 0;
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
            var view = CreateView();
            int count = Math.Max(1, (int)Math.Round(o.Seconds * o.Fps));
            for (int i = 1; i <= count; i++)
            {
                var bitmap = FrameRenderer.Render(view, o.Width, o.Height);
                FrameRenderer.SavePng(bitmap, Path.Combine(o.FramesDir, $"frame_{i:00000}.png"));
            }
            ConsoleOutput.Info($"OK: wrote {count} frames ({o.Width}x{o.Height}, {o.Fps} fps) to {o.FramesDir}");
            return 0;
        }
        catch (Exception ex)
        {
            ConsoleOutput.Error("frames failed: " + ex);
            return 1;
        }
    }

    static int CountPixelsNear(BitmapSource bitmap, Color target, int tolerance)
    {
        int stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        int count = 0;
        for (int p = 0; p < pixels.Length; p += 4) // BGRA
        {
            if (Math.Abs(pixels[p] - target.B) <= tolerance &&
                Math.Abs(pixels[p + 1] - target.G) <= tolerance &&
                Math.Abs(pixels[p + 2] - target.R) <= tolerance)
                count++;
        }
        return count;
    }
}
