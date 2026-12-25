using System.Windows;
using TomatoTower.Core;

namespace TomatoTower.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        StartupOptions options;
        try
        {
            options = StartupOptions.Parse(e.Args);
        }
        catch (ArgumentException ex)
        {
            ConsoleOutput.Error(ex.Message);
            Shutdown(2);
            return;
        }

        switch (options.Mode)
        {
            case AppMode.Check:
                Shutdown(HeadlessModes.RunCheck());
                return;
            case AppMode.Frames:
                Shutdown(HeadlessModes.RunFrames(options));
                return;
            default:
                MainWindow = new MainWindow(new DataStore(options.DataPath ?? DataStore.DefaultPath));
                MainWindow.Show();
                return;
        }
    }
}
