using System.Diagnostics;

namespace TomatoTower.Core;

/// <summary>The only source of time for the app's logic, so tests and frame capture can control it.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

/// <summary>Real time. Reads the wall clock once, then moves forward with a monotonic Stopwatch,
/// so a running session is not thrown off if Windows adjusts the system time.</summary>
public sealed class SystemClock : IClock
{
    readonly DateTime _startUtc = DateTime.UtcNow;
    readonly Stopwatch _elapsed = Stopwatch.StartNew();

    public DateTime UtcNow => _startUtc + _elapsed.Elapsed;
}

/// <summary>A clock that only moves when told to. Used by tests and by --frames.</summary>
public sealed class ManualClock : IClock
{
    public ManualClock(DateTime startUtc) => UtcNow = startUtc;

    public DateTime UtcNow { get; private set; }

    public void Advance(TimeSpan by) => UtcNow += by;

    public void Set(DateTime utcNow) => UtcNow = utcNow;
}
