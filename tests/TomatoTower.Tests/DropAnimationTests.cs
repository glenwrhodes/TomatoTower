using TomatoTower.Core;

namespace TomatoTower.Tests;

public class DropAnimationTests
{
    const double Fall = 500;
    static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void Starts_at_the_top_invisible_and_unsquashed()
    {
        var p = DropAnimation.At(TimeSpan.Zero, Fall);
        Assert.Equal(new DropPose(Fall, 1, 1, 0), p);
        Assert.Equal(0, DropAnimation.At(S(-1), Fall).Opacity);  // before the drop: hidden
    }

    [Fact]
    public void Falls_downward_faster_and_faster_until_it_lands()
    {
        double previousLift = Fall, previousStep = 0;
        for (int k = 1; k <= 8; k++)                             // 0.05 s steps through the 0.45 s fall
        {
            double t = k * 0.05;
            var p = DropAnimation.At(S(t), Fall);
            double step = previousLift - p.Lift;
            Assert.True(step > previousStep, $"should speed up at {t:0.00}s");
            Assert.Equal(1, p.ScaleY);                           // no squash in the air
            previousLift = p.Lift;
            previousStep = step;
        }
        Assert.Equal(0, DropAnimation.At(DropAnimation.FallTime, Fall).Lift);
    }

    [Fact]
    public void Fades_in_quickly_then_stays_opaque()
    {
        Assert.InRange(DropAnimation.At(S(0.04), Fall).Opacity, 0.3, 0.7);
        Assert.Equal(1, DropAnimation.At(DropAnimation.FadeInTime, Fall).Opacity);
    }

    [Fact]
    public void Lands_squashed_wider_and_shorter()
    {
        var p = DropAnimation.At(DropAnimation.FallTime, Fall);
        Assert.Equal(1 - DropAnimation.SquashAmount, p.ScaleY, 6);
        Assert.True(p.ScaleX > 1);
    }

    [Fact]
    public void Overshoots_into_a_stretch_while_settling()
    {
        double minSquash = double.MaxValue;
        for (int ms = 450; ms < 950; ms += 10)                   // through the 0.5 s settle
            minSquash = Math.Min(minSquash, 1 - DropAnimation.At(TimeSpan.FromMilliseconds(ms), Fall).ScaleY);
        Assert.True(minSquash < 0, "should stretch taller than normal at some point");
        Assert.True(minSquash > -0.06, "the stretch should be slight");
    }

    [Fact]
    public void Ends_exactly_at_rest_and_stays_there()
    {
        Assert.Equal(DropPose.Rest, DropAnimation.At(DropAnimation.Duration, Fall));
        Assert.Equal(DropPose.Rest, DropAnimation.At(S(60), Fall));
        Assert.True(DropAnimation.IsFinished(DropAnimation.Duration));
        Assert.False(DropAnimation.IsFinished(DropAnimation.Duration - S(0.01)));

        // Just before the end it is already almost still: no visible jump on the last frame.
        var nearEnd = DropAnimation.At(DropAnimation.Duration - S(1.0 / 60), Fall);
        Assert.InRange(nearEnd.ScaleY, 0.995, 1.005);
    }
}
