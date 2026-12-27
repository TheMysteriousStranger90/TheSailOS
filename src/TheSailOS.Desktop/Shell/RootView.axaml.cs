using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using TheSailOS.Core.Windowing;

namespace TheSailOS.Desktop.Shell;

/// <summary>The whole screen. It looks at every key first, because the shortcuts work wherever the focus is.</summary>
public sealed partial class RootView : UserControl
{
    private static readonly TimeSpan s_refreshInterval = TimeSpan.FromMilliseconds(500);

    private readonly DispatcherTimer _timer = new() { Interval = s_refreshInterval };
    private TopLevel? _top;

    public RootView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
        AddHandler(PointerMovedEvent, (_, _) => ViewModel?.NoteInput(), RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, _) => ViewModel?.NoteInput(), RoutingStrategies.Tunnel);
    }

    private RootViewModel? ViewModel => DataContext as RootViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        // At the top, because keys go there when nothing has the focus, for example after a window was hidden.
        _top = TopLevel.GetTopLevel(this)!;
        _top.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        _top.AddHandler(KeyUpEvent, OnKeyUp, RoutingStrategies.Tunnel);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer.Stop();
        _top?.RemoveHandler(KeyDownEvent, OnKeyDown);
        _top?.RemoveHandler(KeyUpEvent, OnKeyUp);
        _top = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void Refresh()
    {
        ViewModel?.Refresh();

        // The control with the focus may have gone, for example with a line of a list.
        if (_top?.FocusManager?.GetFocusedElement() is null)
        {
            ViewModel?.Desktop?.RequestFocus();
        }
    }

    private void OnKeyUp(object? sender, KeyEventArgs args)
    {
        if (args.Key is Key.LeftAlt or Key.RightAlt)
        {
            ViewModel?.Desktop?.AcceptSwitch();
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs args)
    {
        ViewModel?.NoteInput();
        if (ViewModel is { Desktop: { } desktop, IsDesktopVisible: true, IsDesktopEnabled: true })
        {
            args.Handled = args.KeyModifiers == KeyModifiers.Alt ? HandleAlt(desktop, args.Key) : Handle(desktop, args.Key);
        }
    }

    private static bool Handle(DesktopViewModel desktop, Key key)
    {
        switch (key)
        {
            case Key.LWin or Key.RWin:
                desktop.ToggleMenu();
                return true;
            case Key.F11 when desktop.Manager.Active is { } window:
                desktop.ToggleFullScreen(window);
                return true;
            case Key.Escape when desktop.IsSwitching:
                desktop.CancelSwitch();
                return true;
            case Key.Escape when desktop.IsSomethingOpen:
                desktop.CloseAll();
                return true;
            default:
                return false;
        }
    }

    private static bool HandleAlt(DesktopViewModel desktop, Key key)
    {
        WindowManager manager = desktop.Manager;
        switch (key)
        {
            case Key.Tab:
                desktop.SwitchWindow(1);
                return true;
            case Key.OemTilde:
                desktop.SwitchWindow(-1);
                return true;
            case Key.Escape when desktop.IsSwitching:
                desktop.CancelSwitch();
                return true;
            case >= Key.D1 and < Key.D1 + WindowManager.WorkspaceCount:
                manager.SwitchWorkspace(key - Key.D1);
                return true;
            case Key.N:
                desktop.TogglePanel("notifications");
                return true;
            case Key.L:
                desktop.Lock();
                return true;
            case Key.P:
                _ = desktop.TakeScreenshotAsync();
                return true;
        }

        if (manager.Active is not { } window)
        {
            return false;
        }

        switch (key)
        {
            // Not the arrows to the sides: Cosmos goes to the next console with them.
            case Key.A:
                manager.Place(window, WindowPlacement.Left);
                return true;
            case Key.D:
                manager.Place(window, WindowPlacement.Right);
                return true;
            case Key.W or Key.Up:
                manager.Place(window, WindowPlacement.Maximized);
                return true;
            case Key.S or Key.Down:
                manager.Lower(window);
                return true;
            case Key.Q:
                desktop.CloseActive();
                return true;
            default:
                return false;
        }
    }
}
