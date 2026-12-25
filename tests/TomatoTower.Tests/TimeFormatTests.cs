using TomatoTower.Core;

namespace TomatoTower.Tests;

public class TimeFormatTests
{
    [Theory]
    [InlineData(1500.0, "25:00")]  // full work session
    [InlineData(1499.2, "25:00")]  // partial second rounds up
    [InlineData(59.0, "00:59")]
    [InlineData(0.4, "00:01")]
    [InlineData(0.0, "00:00")]
    [InlineData(-3.0, "00:00")]    // overrun clamps
    [InlineData(5400.0, "90:00")]  // minutes not capped at 59
    public void Countdown_formats_mm_ss(double seconds, string expected)
    {
        Assert.Equal(expected, TimeFormat.Countdown(TimeSpan.FromSeconds(seconds)));
    }
}
