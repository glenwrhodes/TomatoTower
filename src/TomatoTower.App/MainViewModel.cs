using System.Reflection;
using System.Windows.Input;
using TomatoTower.Core;

namespace TomatoTower.App;

public sealed class MainViewModel : ObservableObject
{
    readonly PomodoroTimer _timer;
    string _timeText = "";
    string _toggleText = "";

    public MainViewModel(PomodoroTimer timer)
    {
        _timer = timer;
        ToggleCommand = new RelayCommand(() => { _timer.Toggle(); Refresh(); });
        Refresh();
    }

    public PomodoroTimer Timer => _timer;

    public string TimeText { get => _timeText; private set => Set(ref _timeText, value); }

    /// <summary>Start / Pause / Resume, matching what the button will do.</summary>
    public string ToggleText { get => _toggleText; private set => Set(ref _toggleText, value); }

    public ICommand ToggleCommand { get; }

    public string CopyrightText { get; } =
        typeof(MainViewModel).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright
        ?? "© 2026 Tiny Moosh Games Inc.";

    /// <summary>Called on every UI tick (or every captured frame).</summary>
    public void Refresh()
    {
        _timer.Tick();
        TimeText = TimeFormat.Countdown(_timer.Remaining);
        ToggleText = _timer.State switch
        {
            TimerState.Running => "Pause",
            TimerState.Paused => "Resume",
            _ => "Start",
        };
    }
}
