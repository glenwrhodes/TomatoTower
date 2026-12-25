using System.Windows;
using System.Windows.Media;
using TomatoTower.Core;

namespace TomatoTower.App.Views;

/// <summary>Draws today's tower. <see cref="Blocks"/> has one entry per block, bottom first:
/// seconds since that block was dropped, or +infinity for a block that is already resting.
/// Resting places come from <see cref="TowerLayout"/>, motion from <see cref="DropAnimation"/>.
/// Every other block is drawn a shade lighter so the courses read as separate blocks.</summary>
public sealed class TowerView : FrameworkElement
{
    public static readonly DependencyProperty BlockHeightProperty = DependencyProperty.Register(
        nameof(BlockHeight), typeof(double), typeof(TowerView),
        new FrameworkPropertyMetadata(TowerLayout.BlockHeight, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BlocksProperty = DependencyProperty.Register(
        nameof(Blocks), typeof(IReadOnlyList<double>), typeof(TowerView),
        new FrameworkPropertyMetadata(Array.Empty<double>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(TowerView),
        new FrameworkPropertyMetadata(Brushes.Tomato, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double> Blocks
    {
        get => (IReadOnlyList<double>)GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Full-size block height in layout units (smaller for the mini window's tower).</summary>
    public double BlockHeight
    {
        get => (double)GetValue(BlockHeightProperty);
        set => SetValue(BlockHeightProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var ages = Blocks ?? [];
        var layout = TowerLayout.Compute(ages.Count, ActualWidth, ActualHeight, BlockHeight);
        double dropStartAboveArea = BlockHeight * 0.6;   // a dropping block starts just above the area
        for (int i = 0; i < layout.Count; i++)
        {
            var b = layout[i];
            double age = ages[i];
            var pose = double.IsPositiveInfinity(age)
                ? DropPose.Rest
                : DropAnimation.At(TimeSpan.FromSeconds(age), fallDistance: b.Y + b.Height + dropStartAboveArea);
            if (pose.Opacity <= 0) continue;

            double opacity = pose.Opacity * (i % 2 == 1 ? 0.8 : 1);
            double radius = Math.Min(BlockHeight * 0.15, b.Height / 3);
            bool moving = pose != DropPose.Rest;

            if (moving)
            {
                dc.PushTransform(new TranslateTransform(0, -pose.Lift));
                dc.PushTransform(new ScaleTransform(pose.ScaleX, pose.ScaleY, b.X + b.Width / 2, b.Y + b.Height));
            }
            if (opacity < 1) dc.PushOpacity(opacity);
            dc.DrawRoundedRectangle(Fill, null, new Rect(b.X, b.Y, b.Width, b.Height), radius, radius);
            if (opacity < 1) dc.Pop();
            if (moving) { dc.Pop(); dc.Pop(); }
        }
    }
}
