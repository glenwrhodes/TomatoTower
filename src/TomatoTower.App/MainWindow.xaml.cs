using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using TomatoTower.Core;

namespace TomatoTower.App;

public partial class MainWindow : Window
{
    readonly MainViewModel _vm;
    readonly DispatcherTimer _ticker;
    bool _everyFrame;
    MiniWindow? _mini;

    public MainWindow(DataStore store)
    {
        InitializeComponent();
        var clock = new SystemClock();
        _vm = MainViewModel.Create(clock, animationClock: clock, TimeZoneInfo.Local, store);
        DataContext = _vm;

        // The timer computes time left from timestamps, so the tick rate only affects how
        // promptly the display updates, not accuracy.
        _ticker = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal,
                                      (_, _) => _vm.Refresh(), Dispatcher);

        // While a block is dropping, refresh on every rendered frame so the motion is smooth.
        _vm.PropertyChanged += OnViewModelChanged;
        Closed += (_, _) =>
        {
            _ticker.Stop();
            SetEveryFrame(false);
            if (_mini != null) { _mini.AllowClose = true; _mini.Close(); }
        };
    }

    void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsAnimating)) SetEveryFrame(_vm.IsAnimating);
        if (e.PropertyName == nameof(MainViewModel.IsMini)) SwitchWindows(_vm.IsMini);
    }

    /// <summary>Swaps the big window for the floating mini one, or back. The mini window keeps
    /// wherever it was dragged to for the rest of the session.</summary>
    void SwitchWindows(bool mini)
    {
        if (mini)
        {
            _mini ??= new MiniWindow(_vm);
            _mini.Show();
            Hide();
        }
        else
        {
            Show();
            _mini?.Hide();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }
    }

    void SetEveryFrame(bool on)
    {
        if (on == _everyFrame) return;
        _everyFrame = on;
        if (on) CompositionTarget.Rendering += OnRendering;
        else CompositionTarget.Rendering -= OnRendering;
    }

    void OnRendering(object? sender, EventArgs e) => _vm.Refresh();
}
