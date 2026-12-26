using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Editor;

public sealed partial class EditorView : UserControl
{
    public EditorView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        FindButton.Click += (_, _) => FollowFind();
    }

    /// <summary>Ctrl+F and Escape move the focus too, so they are more than a command.</summary>
    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is EditorViewModel editor
            && (args is { Key: Key.F, KeyModifiers: KeyModifiers.Control } || (args.Key == Key.Escape && editor.IsFinding)))
        {
            editor.ToggleFind();
            FollowFind();
            args.Handled = true;
        }
    }

    private void FollowFind() => Dispatcher.UIThread.Post(
        () =>
        {
            if (DataContext is EditorViewModel { IsFinding: true })
            {
                WantedBox.Focus();
                WantedBox.SelectAll();
            }
            else
            {
                Code.Focus();
            }
        },
        DispatcherPriority.Input);
}
