using System.Reflection;
using System.Windows.Input;
using TomatoTower.Core;

namespace TomatoTower.App;

public sealed class MainViewModel : ObservableObject
{
    readonly PomodoroTimer _timer;
    readonly SessionLog _log;
    readonly IClock _clock;
    readonly TimeZoneInfo _zone;
    string _timeText = "";
    string _toggleText = "";
    string _phaseLabel = "";
    Phase _phase;
    int _todayBlocks = -1;
    string _towerCaption = "";

    public MainViewModel(PomodoroTimer timer, SessionLog log, IClock clock, TimeZoneInfo zone)
    {
        _timer = timer;
        _log = log;
        _clock = clock;
        _zone = zone;
        ToggleCommand = new RelayCommand(() => { _timer.Toggle(); Refresh(); });
        SkipCommand = new RelayCommand(() => { _timer.Skip(); Refresh(); });
        Refresh();
    }

    /// <summary>Wires up a timer and a session log that records the sessions it finishes.
    /// <paramref name="zone"/> decides where "today" starts and ends.</summary>
    public static MainViewModel Create(IClock clock, TimeZoneInfo zone)
    {
        var timer = new PomodoroTimer(clock);
        var log = new SessionLog();
        log.Track(timer);
        return new MainViewModel(timer, log, clock, zone);
    }

    public PomodoroTimer Timer => _timer;

    public SessionLog Log => _log;

    public Phase Phase { get => _phase; private set => Set(ref _phase, value); }

    /// <summary>Work / Break / Long break, shown above the time.</summary>
    public string PhaseLabel { get => _phaseLabel; private set => Set(ref _phaseLabel, value); }

    public string TimeText { get => _timeText; private set => Set(ref _timeText, value); }

    /// <summary>Start / Pause / Resume, matching what the button will do.</summary>
    public string ToggleText { get => _toggleText; private set => Set(ref _toggleText, value); }

    /// <summary>Blocks in today's tower: work sessions that ran out today.</summary>
    public int TodayBlocks { get => _todayBlocks; private set => Set(ref _todayBlocks, value); }

    public string TowerCaption { get => _towerCaption; private set => Set(ref _towerCaption, value); }

    public ICommand ToggleCommand { get; }

    public ICommand SkipCommand { get; }

    public string CopyrightText { get; } =
        typeof(MainViewModel).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright
        ?? "© 2026 Tiny Moosh Games Inc.";

    /// <summary>Called on every UI tick (or every captured frame).</summary>
    public void Refresh()
    {
        _timer.Tick();
        Phase = _timer.Phase;
        PhaseLabel = _timer.Phase switch
        {
            Phase.Work => "Work",
            Phase.ShortBreak => "Break",
            _ => "Long break",
        };
        TimeText = TimeFormat.Countdown(_timer.Remaining);
        ToggleText = _timer.State switch
        {
            TimerState.Running => "Pause",
            TimerState.Paused => "Resume",
            _ => "Start",
        };

        // Recounted every refresh, so the tower empties by itself at midnight.
        var today = SessionLog.DayOf(_clock.UtcNow, _zone);
        TodayBlocks = _log.OnDay(today, _zone).Count;
        TowerCaption = TodayBlocks switch
        {
            0 => "Finish a work session to stack your first block",
            1 => "1 block today",
            int n => $"{n} blocks today",
        };
    }
}
