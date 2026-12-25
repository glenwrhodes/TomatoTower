using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TomatoTower.Core;

namespace TomatoTower.App.Views;

/// <summary>The weekly bar chart, drawn by hand: gridlines with session counts on the left, one
/// bar per day (Monday to Sunday) built from a segment per session in its task's shade, the
/// count above each bar, and day labels underneath with today in bold. Bars grow in when the
/// chart opens, driven by <see cref="SecondsSinceOpen"/> (+infinity means fully grown).</summary>
public sealed class WeekChart : FrameworkElement
{
    const double LeftAxis = 36, TopRoom = 32, BottomLabels = 54, RightPad = 8;
    const double NoTaskOpacity = 0.45;

    static readonly Typeface Regular = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    static readonly Typeface Bold = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public static readonly DependencyProperty WeekProperty = Register(nameof(Week), typeof(Week), null);
    public static readonly DependencyProperty PaletteProperty = Register(nameof(Palette), typeof(IReadOnlyList<Brush>), Array.Empty<Brush>());
    public static readonly DependencyProperty InkProperty = Register(nameof(Ink), typeof(Brush), Brushes.Tomato);
    public static readonly DependencyProperty SecondsSinceOpenProperty = Register(nameof(SecondsSinceOpen), typeof(double), double.PositiveInfinity);
    public static readonly DependencyProperty TodayProperty = Register(nameof(Today), typeof(DateOnly), default(DateOnly));

    static DependencyProperty Register(string name, Type type, object? defaultValue) =>
        DependencyProperty.Register(name, type, typeof(WeekChart),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    public Week? Week { get => (Week?)GetValue(WeekProperty); set => SetValue(WeekProperty, value); }

    /// <summary>Brush for each task shade on the current screen.</summary>
    public IReadOnlyList<Brush> Palette { get => (IReadOnlyList<Brush>)GetValue(PaletteProperty); set => SetValue(PaletteProperty, value); }

    /// <summary>Text, gridline and baseline colour; also (faded) for sessions with no task.</summary>
    public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }

    public double SecondsSinceOpen { get => (double)GetValue(SecondsSinceOpenProperty); set => SetValue(SecondsSinceOpenProperty, value); }

    public DateOnly Today { get => (DateOnly)GetValue(TodayProperty); set => SetValue(TodayProperty, value); }

    /// <summary>Where the bars stand, inside the labels; bars rest on its bottom edge.</summary>
    public Rect PlotArea => new(LeftAxis, TopRoom,
                                Math.Max(0, ActualWidth - LeftAxis - RightPad),
                                Math.Max(0, ActualHeight - TopRoom - BottomLabels));

    public ChartGeometry? Geometry => Week is null ? null : WeekChartLayout.Compute(Week, PlotArea.Width, PlotArea.Height);

    protected override void OnRender(DrawingContext dc)
    {
        if (Week is not Week week || Geometry is not ChartGeometry geo) return;
        var plot = PlotArea;
        var ink = Ink;
        var palette = Palette ?? [];
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // Gridlines and their numbers.
        var gridPen = new Pen(ink, 1);
        gridPen.Freeze();
        int step = WeekChartLayout.GridStep(geo.ScaleMax);
        for (int v = step; v <= geo.ScaleMax; v += step)
        {
            double y = Math.Round(plot.Bottom - v * geo.UnitHeight) + 0.5;
            dc.PushOpacity(0.15);
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
            dc.Pop();
            var label = Text(v.ToString(CultureInfo.InvariantCulture), 13, Regular, ink, dip);
            dc.PushOpacity(0.6);
            dc.DrawText(label, new Point(LeftAxis - 10 - label.Width, y - label.Height / 2));
            dc.Pop();
        }

        // Baseline the bars stand on.
        dc.DrawRoundedRectangle(ink, null, new Rect(plot.Left, plot.Bottom, plot.Width, 4), 2, 2);

        double sinceOpen = SecondsSinceOpen;
        for (int i = 0; i < geo.Bars.Count; i++)
        {
            var bar = geo.Bars[i];
            var day = week.Days[i];
            double progress = double.IsPositiveInfinity(sinceOpen) ? 1 : ChartAnimation.BarProgress(TimeSpan.FromSeconds(sinceOpen), i);
            double visible = day.Count * geo.UnitHeight * progress;
            double centreX = plot.Left + bar.X + bar.Width / 2;

            // The bar grows upward: clip its finished segments to the height reached so far.
            if (visible > 0)
            {
                dc.PushClip(new RectangleGeometry(new Rect(plot.Left + bar.X - 2, plot.Bottom - visible, bar.Width + 4, visible)));
                for (int j = 0; j < bar.Segments.Count; j++)
                {
                    var s = bar.Segments[j];
                    int? shade = day.Shades[j];
                    bool hasShade = shade is int k && k >= 0 && k < palette.Count;
                    double radius = Math.Min(6, s.Height / 3);
                    if (!hasShade) dc.PushOpacity(NoTaskOpacity);
                    dc.DrawRoundedRectangle(hasShade ? palette[shade!.Value] : ink, null,
                        new Rect(plot.Left + s.X, plot.Top + s.Y, s.Width, s.Height), radius, radius);
                    if (!hasShade) dc.Pop();
                }
                dc.Pop();

                var count = Text(day.Count.ToString(CultureInfo.InvariantCulture), 16, Bold, ink, dip);
                dc.PushOpacity(progress);
                dc.DrawText(count, new Point(centreX - count.Width / 2, plot.Bottom - visible - count.Height - 4));
                dc.Pop();
            }

            // Day name and date under the baseline; today in bold at full strength.
            bool isToday = day.Day == Today;
            var name = Text(day.Day.ToString("ddd", CultureInfo.InvariantCulture), 15, isToday ? Bold : Regular, ink, dip);
            var date = Text(isToday ? "Today" : day.Day.Day.ToString(CultureInfo.InvariantCulture), 13, isToday ? Bold : Regular, ink, dip);
            dc.PushOpacity(isToday ? 1 : 0.7);
            dc.DrawText(name, new Point(centreX - name.Width / 2, plot.Bottom + 12));
            dc.DrawText(date, new Point(centreX - date.Width / 2, plot.Bottom + 12 + name.Height));
            dc.Pop();
        }
    }

    static FormattedText Text(string text, double size, Typeface face, Brush brush, double dip) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, dip);
}
