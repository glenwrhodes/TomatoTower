using System.Globalization;
using System.Windows;
using System.Windows.Data;
using TomatoTower.Core;

namespace TomatoTower.App;

/// <summary>Maps a <see cref="Phase"/> to its theme brush. ConverterParameter is "Page" (the
/// background) or "Ink" (text and buttons), giving resource keys like "ShortBreakPageBrush".</summary>
public sealed class PhaseBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var phase = value is Phase p ? p : Phase.Work;
        string key = $"{phase}{parameter}Brush";
        return Application.Current.TryFindResource(key)
               ?? throw new InvalidOperationException($"Theme brush '{key}' is missing.");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
