using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace TheSailOS.Desktop.Apps.Player;

public sealed partial class PlayerView : UserControl
{
    public PlayerView()
    {
        InitializeComponent();
        TrackList.DoubleTapped += (_, _) => (DataContext as PlayerViewModel)?.PlaySelected();
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    private void OnKey(object? sender, KeyEventArgs args)
    {
        if (DataContext is not PlayerViewModel player || args.KeyModifiers != KeyModifiers.None)
        {
            return;
        }

        switch (args.Key)
        {
            case Key.Space:
                player.PlayOrPause();
                break;
            case Key.Enter:
                player.PlaySelected();
                break;
            case Key.Right:
                player.ShowNext();
                break;
            case Key.Left:
                player.ShowPrevious();
                break;
            default:
                return;
        }

        args.Handled = true;
    }
}
