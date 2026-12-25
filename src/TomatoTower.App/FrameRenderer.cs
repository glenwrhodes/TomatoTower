using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TomatoTower.App;

/// <summary>Renders a WPF element straight to a bitmap with RenderTargetBitmap.
/// Nothing is shown on screen and nothing is captured from the screen.</summary>
public static class FrameRenderer
{
    /// <summary>The layout size (in device-independent units) the UI is designed at.
    /// Output pixels are scaled from this, so 1920x1080 renders the same layout at 1.5x.</summary>
    public const double DesignWidth = 1280;

    public static BitmapSource Render(FrameworkElement view, int pixelWidth, int pixelHeight)
    {
        double scale = pixelWidth / DesignWidth;
        var logical = new Size(DesignWidth, pixelHeight / scale);

        FlushDispatcher(view.Dispatcher);
        view.Measure(logical);
        view.Arrange(new Rect(logical));
        view.UpdateLayout();

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(view);
        bitmap.Freeze();
        return bitmap;
    }

    public static void SavePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>Lets pending bindings and layout work run before a frame is taken.</summary>
    static void FlushDispatcher(Dispatcher dispatcher) =>
        dispatcher.Invoke(DispatcherPriority.Background, new Action(() => { }));
}
