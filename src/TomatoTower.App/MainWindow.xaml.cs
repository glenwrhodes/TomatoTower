using System.Windows;
using System.Windows.Threading;
using TomatoTower.Core;

namespace TomatoTower.App;

public partial class MainWindow : Window
{
    readonly DispatcherTimer _ticker;

    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainViewModel(new PomodoroTimer(new SystemClock(), PomodoroTimer.DefaultWorkLength));
        DataContext = vm;

        // The timer computes time left from timestamps, so the tick rate only affects how
        // promptly the display updates, not accuracy.
        _ticker = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal,
                                      (_, _) => vm.Refresh(), Dispatcher);
        Closed += (_, _) => _ticker.Stop();
    }
}
