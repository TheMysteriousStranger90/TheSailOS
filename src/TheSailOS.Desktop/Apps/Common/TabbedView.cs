using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>The view of an application with tabs: Ctrl+T, Ctrl+W and Ctrl+Tab.</summary>
public abstract class TabbedView : UserControl
{
    protected TabbedView() => AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);

    /// <summary>The shell uses Ctrl+W and others itself, so a terminal needs Shift too.</summary>
    protected virtual KeyModifiers Modifiers => KeyModifiers.Control;

    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not TabbedViewModel tabs || args.KeyModifiers != Modifiers)
        {
            return;
        }

        switch (args.Key)
        {
            case Key.T when tabs.HasRoom:
                tabs.AddTabCommand.Execute(null);
                break;
            case Key.W:
                tabs.CloseCurrentCommand.Execute(null);
                break;
            case Key.Tab:
                tabs.Move(1);
                break;
            default:
                return;
        }

        args.Handled = true;
    }
}
