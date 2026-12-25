using System.Runtime.InteropServices;

namespace TomatoTower.App;

/// <summary>This is a GUI (WinExe) app, so it has no console of its own. When stdout is piped
/// or redirected, Console writes already reach it. Otherwise attach to the parent console
/// (if there is one) so --check / --frames can report. Never creates a console window.</summary>
static class ConsoleOutput
{
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int processId);
    const int AttachParentProcess = -1;
    static bool _ready;

    static void Ensure()
    {
        if (_ready) return;
        _ready = true;
        if (!Console.IsOutputRedirected || !Console.IsErrorRedirected)
            AttachConsole(AttachParentProcess);
    }

    public static void Info(string message) { Ensure(); Console.Out.WriteLine(message); Console.Out.Flush(); }
    public static void Error(string message) { Ensure(); Console.Error.WriteLine("ERROR: " + message); Console.Error.Flush(); }
}
