using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>Looks up the theme brush for a task shade on the current screen: "LightShadeN"
/// on the cream work screen, "DarkShadeN" on the red break screens.</summary>
public static class ShadePalette
{
    public static Brush For(Phase phase, int shade)
    {
        string key = $"{(phase == Phase.Work ? "Light" : "Dark")}Shade{shade}Brush";
        return (Brush)(Application.Current.TryFindResource(key)
                       ?? throw new InvalidOperationException($"Theme brush '{key}' is missing."));
    }

    public static IReadOnlyList<Brush> All(Phase phase) =>
        Enumerable.Range(0, TaskShades.Count).Select(i => For(phase, i)).ToArray();
}

/// <summary>Phase → the list of shade brushes for that screen (for the tower).</summary>
public sealed class PhasePaletteConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        ShadePalette.All(value is Phase p ? p : Phase.Work);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>[Phase, shade index] → that shade's brush (for a task row's swatch).</summary>
public sealed class ShadeBrushConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values is [Phase phase, int shade] ? ShadePalette.For(phase, shade) : Brushes.Transparent;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
