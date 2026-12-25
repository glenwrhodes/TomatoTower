using System.Reflection;
using TomatoTower.Core;

namespace TomatoTower.App;

public sealed class MainViewModel
{
    public string TimeText { get; } = TimeFormat.Countdown(TimeSpan.FromMinutes(25));

    public string CopyrightText { get; } =
        typeof(MainViewModel).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright
        ?? "© 2026 Tiny Moosh Games Inc.";
}
