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

        // --check and --frames run unattended (CI, scripts). Any error that slips past them must
        // print and exit non-zero, never stop on an error dialog nobody can click.
        if (options.Mode != AppMode.Normal)
        {
            DispatcherUnhandledException += (_, ex) =>
            {
                ConsoleOutput.Error("unexpected error: " + ex.Exception);
                ex.Handled = true;
                Shutdown(1);
            };
            AppDomain.CurrentDomain.UnhandledException += (_, ex) =>
            {
                ConsoleOutput.Error("unexpected error: " + ex.ExceptionObject);
                Environment.Exit(1);
            };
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
