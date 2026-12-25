using System.ComponentModel;
using System.Windows;
using System.Windows.Input;

namespace TomatoTower.App;

/// <summary>The small borderless timer that floats above other windows. Drag it by any part of
/// the card that isn't a button. Closing it (Alt+F4) goes back to the main window instead,
/// unless the whole app is closing.</summary>
public partial class MiniWindow : Window
{
    readonly MainViewModel _vm;

    public MiniWindow(MainViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;

        // Start in the top-right corner of the screen's work area.
        var area = SystemParameters.WorkArea;
        Loaded += (_, _) =>
        {
            Left = area.Right - ActualWidth - 24;
            Top = area.Top + 24;
        };
    }

    /// <summary>Set by the main window when the app is shutting down.</summary>
    public bool AllowClose { get; set; }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose) return;
        e.Cancel = true;
        _vm.ShowMainCommand.Execute(null);
    }
}
