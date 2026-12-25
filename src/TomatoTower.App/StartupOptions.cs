using System.Globalization;
using System.IO;

namespace TomatoTower.App;

public enum AppMode { Normal, Check, Frames }

public enum PressAction { Start, Pause, Toggle, Skip, Mini, Main, Select, Done, Undone, Add, Stats, Timer }

/// <summary>A scripted press in a --frames take, at a time measured in take (video) seconds.
/// <see cref="Argument"/> is the row number for select/done/undone and the title for add.</summary>
public sealed record Press(double AtSeconds, PressAction Action, string? Argument = null)
{
    /// <summary>The 1-based row number for select / done / undone.</summary>
    public int Row => int.Parse(Argument!, CultureInfo.InvariantCulture);
}

/// <summary>Command line:
///   (none)                      normal window, saving to %APPDATA%\TomatoTower\data.json
///   --data PATH                 use another data file (normal and --frames modes; --check always
///                               uses a throwaway file, and --frames refuses the real one)
///   --check                     build the UI offscreen, verify it renders and the timer runs, exit (no window)
///   --frames DIR                render frames offscreen to DIR/frame_00001.png ... (no window)
///       --fps N                 frames per second of video (default 30)
///       --seconds N             length of the take in video seconds (default 2)
///       --size WxH              output pixels (default 1920x1080)
///       --speed N               app time runs N times faster than video time (default 1; 60 = a minute per second)
///       --start                 press Start at the beginning of the take (same as --press 0:start)
///       --task TITLE            put a task in the list before the take starts (repeatable; the
///                               first one becomes the active task)
///       --press T:ACTION        press a button at video second T (repeatable). ACTION is one of:
///                                 start, pause, toggle, skip  the timer buttons
///                                 mini, main                  switch to the mini window (drawn at its real
///                                                             size centred on a backdrop) or back
///                                 select:N                    make task row N (from 1) the active task
///                                 done:N, undone:N            tick task row N off, or back on
///                                 add:TITLE                   add a task (TITLE may contain colons)
///                                 stats, timer                switch to the weekly chart, or back
///       --demo-week             fill this week's earlier days with made-up sessions (in memory only;
///                               not allowed with --data). Adds three demo tasks if there are none.</summary>
public sealed class StartupOptions
{
    readonly List<Press> _presses = [];
    readonly List<string> _tasks = [];

    static readonly Dictionary<string, PressAction> ActionNames = Enum.GetValues<PressAction>()
        .ToDictionary(a => a.ToString().ToLowerInvariant(), a => a);

    public AppMode Mode { get; private set; } = AppMode.Normal;
    public string FramesDir { get; private set; } = "";
    public int Fps { get; private set; } = 30;
    public double Seconds { get; private set; } = 2;
    public int Width { get; private set; } = 1920;
    public int Height { get; private set; } = 1080;
    public double Speed { get; private set; } = 1;

    /// <summary>The --data file, or null if none was given.</summary>
    public string? DataPath { get; private set; }

    /// <summary>--demo-week: made-up sessions for this week's earlier days.</summary>
    public bool DemoWeek { get; private set; }

    /// <summary>Presses in time order (ties keep the order given on the command line).</summary>
    public IReadOnlyList<Press> Presses => _presses.OrderBy(p => p.AtSeconds).ToList();

    /// <summary>Tasks to put in the list before the take starts, in order.</summary>
    public IReadOnlyList<string> Tasks => _tasks;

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
                case "--data": o.DataPath = Path.GetFullPath(Next()); break;
                case "--demo-week": o.DemoWeek = true; break;
                case "--task":
                    string title = Next();
                    if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("--task needs a title");
                    o._tasks.Add(title);
                    break;
                case "--size":
                    string[] wh = Next().ToLowerInvariant().Split('x');
                    if (wh.Length != 2) throw new ArgumentException("--size must look like 1920x1080");
                    o.Width = PositiveInt(a, wh[0]);
                    o.Height = PositiveInt(a, wh[1]);
                    break;
                default: throw new ArgumentException($"Unknown argument: {a}");
            }
        }
        if (o.DemoWeek && o.DataPath is not null)
            throw new ArgumentException("--demo-week makes up sessions in memory only; it can't be used with --data");
        return o;
    }

    /// <summary>Parses T:ACTION or T:ACTION:ARGUMENT. Everything after the second colon is the
    /// argument, so an add:TITLE title can itself contain colons.</summary>
    static Press ParsePress(string s)
    {
        string Bad(string why) => $"--press: '{s}' {why}. Examples: 3.5:pause, 2:select:1, 4:done:2, 1:add:Email Sam";

        string[] parts = s.Split(':', 3);
        if (parts.Length < 2
            || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double at) || at < 0)
            throw new ArgumentException(Bad("should start with a time in seconds and a colon"));
        if (!ActionNames.TryGetValue(parts[1].ToLowerInvariant(), out var action))
            throw new ArgumentException(Bad($"has an unknown action '{parts[1]}' (use {string.Join(", ", ActionNames.Keys)})"));
        string? argument = parts.Length == 3 ? parts[2] : null;

        switch (action)
        {
            case PressAction.Select or PressAction.Done or PressAction.Undone:
                if (argument is null || !int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int row) || row < 1)
                    throw new ArgumentException(Bad($"needs a task row number from 1 after {parts[1]}:"));
                break;
            case PressAction.Add:
                if (string.IsNullOrWhiteSpace(argument))
                    throw new ArgumentException(Bad("needs a task title after add:"));
                break;
            default:
                if (argument is not null) throw new ArgumentException(Bad($"has an extra value; {parts[1]} takes none"));
                break;
        }
        return new Press(at, action, argument);
    }

    static int PositiveInt(string name, string s) =>
        int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive whole number");

    static double PositiveDouble(string name, string s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v > 0
            ? v : throw new ArgumentException($"{name}: '{s}' is not a positive number");
}
