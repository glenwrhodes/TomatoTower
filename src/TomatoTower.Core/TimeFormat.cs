namespace TomatoTower.Core;

public static class TimeFormat
{
    /// <summary>Formats a countdown as mm:ss. Partial seconds round up, so 24:59.2 shows 25:00
    /// and the display only reads 00:00 when the time is really up. Negative times clamp to 00:00.
    /// Minutes are not capped at 59 (90 minutes shows 90:00).</summary>
    public static string Countdown(TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero) return "00:00";
        long totalSeconds = (long)Math.Ceiling(remaining.TotalSeconds);
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }
}
