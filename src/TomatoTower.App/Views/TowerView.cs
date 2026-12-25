using System.Windows;
using System.Windows.Media;
using TomatoTower.Core;

namespace TomatoTower.App.Views;

/// <summary>One block of the tower, bottom first. <see cref="SecondsSinceDrop"/> is +infinity for
/// a block at rest. <see cref="Shade"/> is the task's shade index, or null for a session that
/// had no task (drawn faded in the ink colour).</summary>
public readonly record struct TowerBlock(double SecondsSinceDrop, int? Shade)
{
    public bool IsResting => double.IsPositiveInfinity(SecondsSinceDrop);
}

/// <summary>Draws today's tower. Resting places come from <see cref="TowerLayout"/>, motion from
/// <see cref="DropAnimation"/>, colours from <see cref="Palette"/> (one brush per task shade).</summary>
public sealed class TowerView : FrameworkElement
{
    /// <summary>Opacity of blocks from sessions that had no task.</summary>
    const double NoTaskOpacity = 0.45;

    /// <summary>Opacity of the outline drawn for an empty slot.</summary>
    const double EmptySlotOpacity = 0.2;

    public static readonly DependencyProperty MinSlotsProperty = DependencyProperty.Register(
        nameof(MinSlots), typeof(int), typeof(TowerView),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>The tower is laid out for at least this many blocks; slots not yet filled are
    /// drawn as faint outlines, so the tower shows its full height from the first session.</summary>
    public int MinSlots
    {
        get => (int)GetValue(MinSlotsProperty);
        set => SetValue(MinSlotsProperty, value);
    }

    /// <summary>Every slot as drawn, bottom first (blocks, then empty slots), in this element's coordinates.</summary>
    public IReadOnlyList<BlockRect> SlotRects() =>
        TowerLayout.Slots((Blocks ?? []).Count, ActualWidth, ActualHeight, BlockHeight, MinSlots);

    public static readonly DependencyProperty BlockHeightProperty = DependencyProperty.Register(
        nameof(BlockHeight), typeof(double), typeof(TowerView),
        new FrameworkPropertyMetadata(TowerLayout.BlockHeight, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BlocksProperty = DependencyProperty.Register(
        nameof(Blocks), typeof(IReadOnlyList<TowerBlock>), typeof(TowerView),
        new FrameworkPropertyMetadata(Array.Empty<TowerBlock>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill), typeof(Brush), typeof(TowerView),
        new FrameworkPropertyMetadata(Brushes.Tomato, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaletteProperty = DependencyProperty.Register(
        nameof(Palette), typeof(IReadOnlyList<Brush>), typeof(TowerView),
        new FrameworkPropertyMetadata(Array.Empty<Brush>(), FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<TowerBlock> Blocks
    {
        get => (IReadOnlyList<TowerBlock>)GetValue(BlocksProperty);
        set => SetValue(BlocksProperty, value);
    }

    /// <summary>Ink colour, used (faded) for blocks with no task.</summary>
    public Brush Fill
    {
        get => (Brush)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    /// <summary>Brush for each task shade on the current screen.</summary>
    public IReadOnlyList<Brush> Palette
    {
        get => (IReadOnlyList<Brush>)GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    /// <summary>Full-size block height in layout units (smaller for the mini window's tower).</summary>
    public double BlockHeight
    {
        get => (double)GetValue(BlockHeightProperty);
        set => SetValue(BlockHeightProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var blocks = Blocks ?? [];
        var palette = Palette ?? [];
        var layout = SlotRects();
        double dropStartAboveArea = BlockHeight * 0.6;   // a dropping block starts just above the area

        // Empty slots first, as faint outlines in the ink colour.
        if (layout.Count > blocks.Count)
        {
            var outline = new Pen(Fill, Math.Max(1.5, BlockHeight * 0.025));
            outline.Freeze();
            dc.PushOpacity(EmptySlotOpacity);
            for (int i = blocks.Count; i < layout.Count; i++)
            {
                var b = layout[i];
                double inset = outline.Thickness / 2, radius = Math.Min(BlockHeight * 0.15, b.Height / 3);
                dc.DrawRoundedRectangle(null, outline, new Rect(b.X + inset, b.Y + inset, b.Width - 2 * inset, b.Height - 2 * inset), radius, radius);
            }
            dc.Pop();
        }

        for (int i = 0; i < blocks.Count; i++)
        {
            var b = layout[i];
            var block = blocks[i];
            var pose = block.IsResting
                ? DropPose.Rest
                : DropAnimation.At(TimeSpan.FromSeconds(block.SecondsSinceDrop), fallDistance: b.Y + b.Height + dropStartAboveArea);
            if (pose.Opacity <= 0) continue;

            bool hasShade = block.Shade is int s && s >= 0 && s < palette.Count;
            var brush = hasShade ? palette[block.Shade!.Value] : Fill;
            double opacity = pose.Opacity * (hasShade ? 1 : NoTaskOpacity);
            double radius = Math.Min(BlockHeight * 0.15, b.Height / 3);
            bool moving = pose != DropPose.Rest;

            if (moving)
            {
                dc.PushTransform(new TranslateTransform(0, -pose.Lift));
                dc.PushTransform(new ScaleTransform(pose.ScaleX, pose.ScaleY, b.X + b.Width / 2, b.Y + b.Height));
            }
            if (opacity < 1) dc.PushOpacity(opacity);
            dc.DrawRoundedRectangle(brush, null, new Rect(b.X, b.Y, b.Width, b.Height), radius, radius);
            if (opacity < 1) dc.Pop();
            if (moving) { dc.Pop(); dc.Pop(); }
        }
    }
}
