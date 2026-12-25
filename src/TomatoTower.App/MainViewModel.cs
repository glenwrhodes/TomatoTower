using System.Reflection;
using System.Windows.Input;
using TomatoTower.Core;

namespace TomatoTower.App;

public sealed class MainViewModel : ObservableObject
{
    readonly PomodoroTimer _timer;
    string _timeText = "";
    string _toggleText = "";
    string _phaseLabel = "";
    Phase _phase;

    public MainViewModel(PomodoroTimer timer)
    {
        _timer = timer;
        ToggleCommand = new RelayCommand(() => { _timer.Toggle(); Refresh(); });
        SkipCommand = new RelayCommand(() => { _timer.Skip(); Refresh(); });
        Refresh();
    }

    public PomodoroTimer Timer => _timer;

    public Phase Phase { get => _phase; private set => Set(ref _phase, value); }

    /// <summary>Work / Break / Long break, shown above the time.</summary>
    public string PhaseLabel { get => _phaseLabel; private set => Set(ref _phaseLabel, value); }

    public string TimeText { get => _timeText; private set => Set(ref _timeText, value); }

    /// <summary>Start / Pause / Resume, matching what the button will do.</summary>
    public string ToggleText { get => _toggleText; private set => Set(ref _toggleText, value); }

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
    }
}
