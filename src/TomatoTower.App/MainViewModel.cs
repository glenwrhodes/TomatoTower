using System.Reflection;
using System.Windows.Input;
using TomatoTower.App.Views;
using TomatoTower.Core;

namespace TomatoTower.App;

public sealed class MainViewModel : ObservableObject
{
    readonly PomodoroTimer _timer;
    readonly SessionLog _log;
    readonly TaskList _tasks;
    readonly IClock _clock;
    readonly IClock _animationClock;
    readonly TimeZoneInfo _zone;
    readonly Dictionary<WorkSession, DateTime> _dropStartedAt = [];  // on the animation clock
    string _timeText = "";
    string _toggleText = "";
    string _phaseLabel = "";
    Phase _phase;
    int _todayBlocks = -1;
    string _towerCaption = "";
    IReadOnlyList<TowerBlock> _towerBlocks = [];
    bool _isAnimating;
    bool _isRunning;
    bool _isMini;
    IReadOnlyList<TaskRowViewModel> _taskRows = [];
    string _newTaskTitle = "";
    string _statusText = "";
    bool _isStats;
    Week? _statsWeek;
    (int Sessions, DateOnly Day) _statsKey = (-1, default);
    DateTime? _statsOpenedAt;                 // on the animation clock, while bars are growing
    double _chartSecondsSinceOpen = double.PositiveInfinity;
    string _statsSummary = "";
    DateOnly _today;

    /// <param name="clock">Drives the timer and decides what "today" is.</param>
    /// <param name="animationClock">Drives block drops. The same clock in the real app; in
    /// --frames it follows video time, so drops stay visible however fast the timer runs.</param>
    public MainViewModel(PomodoroTimer timer, SessionLog log, TaskList tasks, IClock clock, IClock animationClock, TimeZoneInfo zone)
    {
        _timer = timer;
        _log = log;
        _tasks = tasks;
        _clock = clock;
        _animationClock = animationClock;
        _zone = zone;
        _log.SessionAdded += (_, session) =>
        {
            // Only today's sessions are in the tower, so only they drop in.
            if (SessionLog.DayOf(session.EndUtc, _zone) == SessionLog.DayOf(_clock.UtcNow, _zone))
                _dropStartedAt[session] = _animationClock.UtcNow;
            RebuildTaskRows();   // a task's session count just went up
        };
        ToggleCommand = new RelayCommand(() => { _timer.Toggle(); Refresh(); });
        SkipCommand = new RelayCommand(() => { _timer.Skip(); Refresh(); });
        ShowMiniCommand = new RelayCommand(() => IsMini = true);
        ShowMainCommand = new RelayCommand(() => IsMini = false);
        ShowStatsCommand = new RelayCommand(() =>
        {
            if (IsStats) return;
            IsStats = true;
            _statsOpenedAt = _animationClock.UtcNow;   // bars grow in from here
            Refresh();
        });
        ShowTimerCommand = new RelayCommand(() =>
        {
            IsStats = false;
            _statsOpenedAt = null;
            Refresh();
        });
        AddTaskCommand = new RelayCommand(() =>
        {
            if (_tasks.Add(NewTaskTitle) is not null) NewTaskTitle = "";
        });
        _tasks.Changed += (_, _) => RebuildTaskRows();
        RebuildTaskRows();
        Refresh();
    }

    /// <summary>Wires up a timer, a task list, and a session log that records each session the
    /// timer finishes against the task active at that moment.
    /// <paramref name="zone"/> decides where "today" starts and ends. With a <paramref name="store"/>,
    /// tasks and sessions are loaded from its file and saved back after every change; without one
    /// everything stays in memory.</summary>
    public static MainViewModel Create(IClock clock, IClock animationClock, TimeZoneInfo zone, DataStore? store = null)
    {
        var timer = new PomodoroTimer(clock);
        var loaded = store?.Load() ?? LoadResult.Empty();
        loaded.Log.Track(timer, loaded.Tasks);
        var vm = new MainViewModel(timer, loaded.Log, loaded.Tasks, clock, animationClock, zone)
        {
            StatusText = loaded.Problem ?? "",
        };
        if (store is not null && loaded.SafeToSave)
            store.KeepSaved(loaded.Tasks, loaded.Log, e => vm.StatusText = $"Couldn't save your data: {e.Message}");
        return vm;
    }

    /// <summary>A message about saving or loading, shown above the footer; empty when all is well.</summary>
    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public PomodoroTimer Timer => _timer;

    public SessionLog Log => _log;

    public TaskList Tasks => _tasks;

    public IReadOnlyList<TaskRowViewModel> TaskRows
    {
        get => _taskRows;
        private set
        {
            if (Set(ref _taskRows, value)) OnPropertyChanged(nameof(HasNoTasks));
        }
    }

    public bool HasNoTasks => _taskRows.Count == 0;

    /// <summary>What's typed in the "Add a task" box.</summary>
    public string NewTaskTitle { get => _newTaskTitle; set => Set(ref _newTaskTitle, value ?? ""); }

    /// <summary>Adds the typed task (blank text is ignored) and clears the box.</summary>
    public ICommand AddTaskCommand { get; }

    public Phase Phase { get => _phase; private set => Set(ref _phase, value); }

    /// <summary>Work / Break / Long break, shown above the time.</summary>
    public string PhaseLabel { get => _phaseLabel; private set => Set(ref _phaseLabel, value); }

    public string TimeText { get => _timeText; private set => Set(ref _timeText, value); }

    /// <summary>Start / Pause / Resume, matching what the button will do.</summary>
    public string ToggleText { get => _toggleText; private set => Set(ref _toggleText, value); }

    /// <summary>Blocks in today's tower: work sessions that ran out today.</summary>
    public int TodayBlocks { get => _todayBlocks; private set => Set(ref _todayBlocks, value); }

    /// <summary>One entry per block in today's tower, bottom first: how long since it was dropped
    /// (+infinity once at rest) and its task's shade. Only changes when something does.</summary>
    public IReadOnlyList<TowerBlock> TowerBlocks { get => _towerBlocks; private set => Set(ref _towerBlocks, value); }

    /// <summary>True while a block is falling or settling, so the window can redraw every frame.</summary>
    public bool IsAnimating { get => _isAnimating; private set => Set(ref _isAnimating, value); }

    public string TowerCaption { get => _towerCaption; private set => Set(ref _towerCaption, value); }

    /// <summary>Drives the play/pause icon in the mini window.</summary>
    public bool IsRunning { get => _isRunning; private set => Set(ref _isRunning, value); }

    /// <summary>True when the small always-on-top window is showing instead of the main one.</summary>
    public bool IsMini { get => _isMini; private set => Set(ref _isMini, value); }

    public ICommand ToggleCommand { get; }

    public ICommand SkipCommand { get; }

    public ICommand ShowMiniCommand { get; }

    public ICommand ShowMainCommand { get; }

    /// <summary>True when the main window shows the weekly chart instead of the timer and tower.</summary>
    public bool IsStats
    {
        get => _isStats;
        private set
        {
            if (Set(ref _isStats, value)) OnPropertyChanged(nameof(IsTimer));
        }
    }

    public bool IsTimer => !_isStats;

    public ICommand ShowStatsCommand { get; }

    public ICommand ShowTimerCommand { get; }

    /// <summary>This week's chart data (Monday to Sunday). Kept up to date while Stats is showing.</summary>
    public Week? StatsWeek { get => _statsWeek; private set => Set(ref _statsWeek, value); }

    /// <summary>Seconds since Stats opened while the bars are growing; +infinity once grown.</summary>
    public double ChartSecondsSinceOpen { get => _chartSecondsSinceOpen; private set => Set(ref _chartSecondsSinceOpen, value); }

    /// <summary>e.g. "5 – 11 Jan · 12 sessions · 5 h focus"</summary>
    public string StatsSummary { get => _statsSummary; private set => Set(ref _statsSummary, value); }

    /// <summary>Today's date in the user's time zone (the chart highlights it).</summary>
    public DateOnly Today { get => _today; private set => Set(ref _today, value); }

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
        IsRunning = _timer.IsRunning;
        RefreshTower();
    }

    void RebuildTaskRows()
    {
        TaskRows = _tasks.Items.Select((task, i) => new TaskRowViewModel(
            task,
            position: i + 1,
            isActive: task.Id == _tasks.ActiveId,
            sessionCount: _log.CountFor(task.Id),
            select: new RelayCommand(() => _tasks.Select(_tasks.ActiveId == task.Id ? null : task.Id)),
            toggleDone: new RelayCommand(() => _tasks.SetDone(task.Id, !task.IsDone)))).ToList();
    }

    void RefreshTower()
    {
        // Recounted every refresh, so the tower empties by itself at midnight.
        var today = SessionLog.DayOf(_clock.UtcNow, _zone);
        var sessions = _log.OnDay(today, _zone);
        var animationNow = _animationClock.UtcNow;

        var blocks = new TowerBlock[sessions.Count];
        bool moving = false;
        for (int i = 0; i < sessions.Count; i++)
        {
            var shade = TaskShades.For(sessions[i].TaskId);
            blocks[i] = new TowerBlock(double.PositiveInfinity, shade);
            if (!_dropStartedAt.TryGetValue(sessions[i], out var startedAt)) continue;
            var sinceDrop = animationNow - startedAt;
            if (DropAnimation.IsFinished(sinceDrop)) { _dropStartedAt.Remove(sessions[i]); continue; }
            blocks[i] = new TowerBlock(sinceDrop.TotalSeconds, shade);
            moving = true;
        }
        if (!blocks.SequenceEqual(TowerBlocks)) TowerBlocks = blocks;
        bool chartGrowing = RefreshStats(today, animationNow);
        IsAnimating = moving || chartGrowing;

        Today = today;
        TodayBlocks = sessions.Count;
        TowerCaption = TodayBlocks switch
        {
            0 => "Finish a work session to stack your first block",
            1 => "1 block today",
            int n => $"{n} blocks today",
        };
    }

    /// <summary>Keeps the week chart current while Stats is showing. Returns true while its bars
    /// are still growing in.</summary>
    bool RefreshStats(DateOnly today, DateTime animationNow)
    {
        if (!IsStats)
        {
            ChartSecondsSinceOpen = double.PositiveInfinity;
            return false;
        }

        // Rebuilt only when a session is added or the day changes, not on every tick.
        var key = (_log.Sessions.Count, today);
        if (key != _statsKey)
        {
            _statsKey = key;
            var week = WeeklyStats.For(_log.Sessions, today, _zone);
            StatsWeek = week;
            StatsSummary = Summary(week);
        }

        if (_statsOpenedAt is DateTime opened)
        {
            var since = animationNow - opened;
            if (!ChartAnimation.IsFinished(since))
            {
                ChartSecondsSinceOpen = Math.Max(0, since.TotalSeconds);
                return true;
            }
            _statsOpenedAt = null;
        }
        ChartSecondsSinceOpen = double.PositiveInfinity;
        return false;
    }

    static string Summary(Week week)
    {
        var c = System.Globalization.CultureInfo.InvariantCulture;
        string range = week.Monday.Month == week.Sunday.Month
            ? $"{week.Monday.Day} – {week.Sunday.ToString("d MMM", c)}"
            : $"{week.Monday.ToString("d MMM", c)} – {week.Sunday.ToString("d MMM", c)}";
        string sessions = week.Total == 1 ? "1 session" : $"{week.Total} sessions";
        int minutes = (int)Math.Round(week.TotalFocus.TotalMinutes);
        string focus = minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";
        return $"{range} · {sessions} · {focus} of focus";
    }
}
