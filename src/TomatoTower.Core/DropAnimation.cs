namespace TomatoTower.Core;

/// <summary>How a dropping block looks at one moment.
/// <see cref="Lift"/> is the distance above its resting place; the scales apply around the
/// block's bottom centre, so a squash presses it onto the block below.</summary>
public readonly record struct DropPose(double Lift, double ScaleX, double ScaleY, double Opacity)
{
    public static DropPose Rest { get; } = new(0, 1, 1, 1);
}

/// <summary>A new block falls under gravity (easing in), lands with a squash, overshoots into a
/// slight stretch and settles. Pure function of time, so it can be driven by any clock.</summary>
public static class DropAnimation
{
    public static readonly TimeSpan FallTime = TimeSpan.FromSeconds(0.45);
    public static readonly TimeSpan SettleTime = TimeSpan.FromSeconds(0.5);
    public static readonly TimeSpan FadeInTime = TimeSpan.FromSeconds(0.08);
    public static TimeSpan Duration => FallTime + SettleTime;

    /// <summary>How much the block is flattened on landing (0.22 = 22% shorter).</summary>
    public const double SquashAmount = 0.22;

    public static bool IsFinished(TimeSpan sinceDrop) => sinceDrop >= Duration;

    public static DropPose At(TimeSpan sinceDrop, double fallDistance)
    {
        if (sinceDrop < TimeSpan.Zero) return new DropPose(fallDistance, 1, 1, 0); // not dropped yet
        if (IsFinished(sinceDrop)) return DropPose.Rest;

        double t = sinceDrop.TotalSeconds;
        double opacity = Math.Min(1, t / FadeInTime.TotalSeconds);

        if (sinceDrop < FallTime)
        {
            double p = t / FallTime.TotalSeconds;       // 0..1 through the fall
            return new DropPose(fallDistance * (1 - p * p), 1, 1, opacity);
        }

        // Landed: a damped wobble that starts fully squashed and ends exactly at rest.
        double u = (t - FallTime.TotalSeconds) / SettleTime.TotalSeconds; // 0..1 through the settle
        double squash = SquashAmount * Math.Exp(-3 * u) * Math.Cos(2.5 * Math.PI * u) * (1 - u);
        return new DropPose(0, 1 + 0.5 * squash, 1 - squash, opacity);
    }
}
