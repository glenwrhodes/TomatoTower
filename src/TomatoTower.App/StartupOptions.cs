using System.Globalization;
using System.IO;

namespace TomatoTower.App;

public enum AppMode { Normal, Check, Frames }

public enum PressAction { Start, Pause, Toggle, Skip, Mini, Main }

/// <summary>A scripted button press in a --frames take, at a time measured in take (video) seconds.</summary>
public sealed record Press(double AtSeconds, PressAction Action);

/// <summary>Command line:
///   (none)                      normal window
///   --check                     build the UI offscreen, verify it renders and the timer runs, exit (no window)
///   --frames DIR                render frames offscreen to DIR/frame_00001.png ... (no window)
///       --fps N                 frames per second of video (default 30)
///       --seconds N             length of the take in video seconds (default 2)
///       --size WxH              output pixels (default 1920x1080)
///       --speed N               app time runs N times faster than video time (default 1; 60 = a minute per second)
///       --start                 press Start at the beginning of the take (same as --press 0:start)
///       --press T:ACTION        press a button at video second T (repeatable). ACTION is start, pause,
///                               toggle, skip, mini (switch to the mini window, drawn at its real size
///                               centred on a backdrop) or main (back to the big window)</summary>
public sealed class StartupOptions
{
    readonly List<Press> _presses = [];

    public AppMode Mode { get; private set; } = AppMode.Normal;
    public string FramesDir { get; private set; } = "";
    public int Fps { get; private set; } = 30;
    public double Seconds { get; private set; } = 2;
    public int Width { get; private set; } = 1920;
    public int Height { get; private set; } = 1080;
    public double Speed { get; private set; } = 1;

    /// <summary>Presses in time order (ties keep the order given on the command line).</summary>
    public IReadOnlyList<Press> Presses => _presses.OrderBy(p => p.AtSeconds).ToList();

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
                case "--speed": o.Speed = PositiveDouble(a, Next()); break;
                case "--start": o._presses.Add(new Press(0, PressAction.Start)); break;
                case "--press": o._presses.Add(ParsePress(Next())); break;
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

    static Press ParsePress(string s)
    {
        int colon = s.LastIndexOf(':');
        if (colon <= 0
            || !double.TryParse(s[..colon], NumberStyles.Float, CultureInfo.InvariantCulture, out double at) || at < 0
            || !Enum.TryParse(s[(colon + 1)..], ignoreCase: true, out PressAction action)
            || !Enum.IsDefined(action))
            throw new ArgumentException($"--press: '{s}' should look like 3.5:pause (actions: start, pause, toggle, skip, mini, main)");
        return new Press(at, action);
    }

    static int PositiveInt(string name, string s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive whole number");

    static double PositiveDouble(string name, string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive number");
}
