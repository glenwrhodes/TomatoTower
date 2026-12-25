using System.Windows;
using System.Windows.Media;
using TomatoTower.Core;

namespace TomatoTower.App.Views;

/// <summary>Draws today's tower: <see cref="BlockCount"/> flat blocks placed by <see cref="TowerLayout"/>.
/// Every other block is drawn a shade lighter so the courses read as separate blocks.</summary>
public sealed class TowerView : FrameworkElement
{
    public static readonly DependencyProperty BlockCountProperty = DependencyProperty.Register(
        nameof(BlockCount), typeof(int), typeof(TowerView),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(TowerView),
        new FrameworkPropertyMetadata(Brushes.Tomato, FrameworkPropertyMetadataOptions.AffectsRender));

    public int BlockCount
    {
        get => (int)GetValue(BlockCountProperty);
        set => SetValue(BlockCountProperty, value);
    }

    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var blocks = TowerLayout.Compute(BlockCount, ActualWidth, ActualHeight);
        for (int i = 0; i < blocks.Count; i++)
        {
            var b = blocks[i];
            double radius = Math.Min(6, b.Height / 3);
            bool lighter = i % 2 == 1;
            if (lighter) dc.PushOpacity(0.8);
            dc.DrawRoundedRectangle(Fill, null, new Rect(b.X, b.Y, b.Width, b.Height), radius, radius);
            if (lighter) dc.Pop();
        }
    }
}
