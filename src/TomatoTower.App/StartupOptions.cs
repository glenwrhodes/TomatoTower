using System.Globalization;
using System.IO;

namespace TomatoTower.App;

public enum AppMode { Normal, Check, Frames }

/// <summary>Command line:
///   (none)                      normal window
///   --check                     build the UI offscreen, verify it renders, exit (no window)
///   --frames DIR [--fps N] [--seconds N] [--size WxH]
///                               render frames offscreen to DIR/frame_00001.png ... (no window)</summary>
public sealed class StartupOptions
{
    public AppMode Mode { get; private set; } = AppMode.Normal;
    public string FramesDir { get; private set; } = "";
    public int Fps { get; private set; } = 30;
    public double Seconds { get; private set; } = 2;
    public int Width { get; private set; } = 1920;
    public int Height { get; private set; } = 1080;

    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        var o = new StartupOptions();
        for (int i = 0; i < args.Count; i++)
        {
            string a = args[i];
            string Next() => i + 1 < args.Count ? args[++i] : throw new ArgumentException($"{a} needs a value");
            switch (a)
            {
                case "--check": o.Mode = AppMode.Check; break;
                case "--frames": o.Mode = AppMode.Frames; o.FramesDir = Path.GetFullPath(Next()); break;
                case "--fps": o.Fps = PositiveInt(a, Next()); break;
                case "--seconds": o.Seconds = PositiveDouble(a, Next()); break;
                case "--size":
                    string[] wh = Next().ToLowerInvariant().Split('x');
                    if (wh.Length != 2) throw new ArgumentException("--size must look like 1920x1080");
                    o.Width = PositiveInt(a, wh[0]);
                    o.Height = PositiveInt(a, wh[1]);
                    break;
                default: throw new ArgumentException($"Unknown argument: {a}");
            }
        }
        return o;
    }

    static int PositiveInt(string name, string s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive whole number");

    static double PositiveDouble(string name, string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive number");
}
