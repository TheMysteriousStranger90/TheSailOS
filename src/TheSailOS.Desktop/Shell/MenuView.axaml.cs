using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Shell;

public sealed partial class MenuView : UserControl
{
    public MenuView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => SearchBox.Focus(), DispatcherPriority.Input);
    }

    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not MenuViewModel menu)
        {
            return;
        }

        switch (args.Key)
        {
            case Key.Down or Key.Tab:
                menu.Move(1);
                break;
            case Key.Up:
                menu.Move(-1);
                break;
            case Key.Enter:
                menu.RunSelectedCommand.Execute(null);
                break;
            default:
                return;
        }

        args.Handled = true;
    }
}
