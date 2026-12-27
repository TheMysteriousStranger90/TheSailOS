using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using TheSailOS.Core.Windowing;

namespace TheSailOS.Desktop.Windows;

/// <summary>A window with its title bar. It only passes the mouse on; <see cref="WindowManager"/> decides what happens.</summary>
public sealed partial class WindowFrame : UserControl
{
    /// <summary>Marks the control in an application that gets the keys first.</summary>
    private const string StartClass = "start";

    /// <summary>Where the user was typing.</summary>
    private InputElement? _lastFocused;

    public WindowFrame()
    {
        InitializeComponent();
        AddHandler(GotFocusEvent, (_, args) => _lastFocused = args.Source as InputElement, handledEventsToo: true);

        // Before the content gets the click, so that a click into any part of a window brings it to the front.
        AddHandler(PointerPressedEvent, OnAnyPress, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, OnAnyMove, RoutingStrategies.Tunnel);
        TitleBar.PointerPressed += OnTitlePressed;
        TitleBar.DoubleTapped += (_, _) => ViewModel?.ToggleMaximizedCommand.Execute(null);
        Follow(TitleBar);
        foreach (Control grip in Grips.Children)
        {
            grip.PointerPressed += OnGripPressed;
            Follow(grip);
        }
    }

    private WindowViewModel? ViewModel => DataContext as WindowViewModel;

    /// <summary>
    /// Gives the keys to the content: to the control that had them last, or to the one with the class
    /// <c>start</c>, or to the first one that takes them.
    /// </summary>
    public void FocusContent()
    {
        if (IsKeyboardFocusWithin)
        {
            return;
        }

        if (_lastFocused is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true } last && last != this && this.IsVisualAncestorOf(last))
        {
            last.Focus();
            return;
        }

        InputElement[] candidates =
        [
            .. Client.GetVisualDescendants().OfType<InputElement>()
                .Where(element => element is { Focusable: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true }),
        ];
        InputElement? target = candidates.FirstOrDefault(element => element.Classes.Contains(StartClass)) ?? candidates.FirstOrDefault();
        if (target is not null)
        {
            target.Focus();
        }
        else
        {
            Focusable = true;
            Focus();
        }
    }

    private void Follow(Control control)
    {
        control.PointerMoved += (_, args) =>
        {
            if (args.Pointer.Captured == control && ViewModel is { } window)
            {
                (int x, int y) = GetPosition(args);
                window.Manager.Continue(x, y);
            }
        };
        control.PointerReleased += (_, _) => ViewModel?.Manager.EndOperation();
        control.PointerCaptureLost += (_, args) =>
        {
            // The text in the title loses the mouse too, namely to the title bar.
            if (args.Source == control)
            {
                ViewModel?.Manager.EndOperation();
            }
        };
    }

    private void OnAnyPress(object? sender, PointerPressedEventArgs args) => ViewModel?.Manager.Activate(ViewModel.Window);

    /// <summary>Brings the title bar back for somebody who does not know the key.</summary>
    private void OnAnyMove(object? sender, PointerEventArgs args)
    {
        if (ViewModel is { IsFullScreen: true } window)
        {
            double y = args.GetPosition(this).Y;
            window.IsReached = y < 2 || (window.IsReached && y <= WindowManager.TitleHeight);
        }
    }

    private void OnTitlePressed(object? sender, PointerPressedEventArgs args)
    {
        if (ViewModel is { } window && args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            (int x, int y) = GetPosition(args);
            window.Manager.BeginMove(window.Window, x, y);
            args.Pointer.Capture(TitleBar);
        }
    }

    private void OnGripPressed(object? sender, PointerPressedEventArgs args)
    {
        if (ViewModel is { } window && sender is Control { Tag: WindowEdges edges } grip && args.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            (int x, int y) = GetPosition(args);
            window.Manager.BeginResize(window.Window, edges, x, y);
            args.Pointer.Capture(grip);
            args.Handled = true;
        }
    }

    /// <summary>On the desktop, not in the window, which moves itself.</summary>
    private (int X, int Y) GetPosition(PointerEventArgs args)
    {
        Point point = args.GetPosition(Parent as Visual);
        return ((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }
}
