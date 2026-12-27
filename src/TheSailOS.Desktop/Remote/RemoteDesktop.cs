using Avalonia;
using Avalonia.Input;
using TheSailOS.AvaloniaBackend;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.Core.Network.Remote.Screen;
using TheSailOS.Core.Preferences;

namespace TheSailOS.Desktop.Remote;

/// <summary>
/// Connects the desktop with <see cref="RemoteScreen"/>: frames, the shape of the mouse and what is copied go out, and
/// what somebody does in the browser comes in. Everything here runs on the UI thread.
/// </summary>
public sealed class RemoteDesktop
{
    private readonly SailAvaloniaHost _host;
    private readonly RemoteScreen _screen;

    /// <summary>Another one than that of the mouse at the machine: that one goes on reporting its own place.</summary>
    private readonly InputBuffer _input = new();

    /// <summary>What has just come from the browser needs not go back there.</summary>
    private bool _isPasting;

    public RemoteDesktop(SailAvaloniaHost host, RemoteScreen screen)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(screen);

        _host = host;
        _screen = screen;
        host.FrameShown += Present;
        host.PointerShapeChanged += ShowPointer;
        host.ClipboardChanged += SendClipboard;
    }

    /// <summary>The desktop can be seen from now on.</summary>
    public void Open(DesktopPreferences preferences)
    {
        Use(preferences);
        _screen.Open(_host.Frame.Width, _host.Frame.Height);
        ShowPointer();
    }

    public void Close() => _screen.Close();

    /// <summary>Follows how the user likes the mouse.</summary>
    public void Use(DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _input.IsLeftHanded = preferences.IsLeftHanded;
        _input.IsScrollReversed = preferences.IsScrollReversed;
    }

    /// <summary>Called again and again: passes on what was done in the browser.</summary>
    public void Update()
    {
        if (_screen.TakeWantsAll())
        {
            _screen.Present(_host.Frame.Pixels, new ScreenArea(0, 0, _host.Frame.Width, _host.Frame.Height));
        }

        foreach (ScreenInput input in _screen.TakeInput())
        {
            KeyModifiers modifiers = KeyModifiers.None;
            modifiers |= (input.Modifiers & 1) != 0 ? KeyModifiers.Shift : 0;
            modifiers |= (input.Modifiers & 2) != 0 ? KeyModifiers.Control : 0;
            modifiers |= (input.Modifiers & 4) != 0 ? KeyModifiers.Alt : 0;
            switch (input.Kind)
            {
                case ScreenInputKind.Mouse:
                    _input.SetModifiers(modifiers);
                    _input.SetPointer(
                        Math.Clamp(input.X, 0, _host.Frame.Width - 1), Math.Clamp(input.Y, 0, _host.Frame.Height - 1), ToButtons(input.Buttons), modifiers);
                    break;
                case ScreenInputKind.Wheel:
                    _input.Scroll(input.Lines, modifiers);
                    break;
                case ScreenInputKind.Key when BrowserKeys.Find(input.Code) is { } key:
                    _input.PressKey(key, modifiers, input.Text.Length == 0 ? null : input.Text);
                    break;
                case ScreenInputKind.Clipboard:
                    // The key that inserts it comes right behind.
                    _input.DispatchTo(_host.Input);
                    _isPasting = true;
                    _ = _host.SetClipboardTextAsync(input.Text);
                    _isPasting = false;
                    break;
            }
        }

        _input.DispatchTo(_host.Input);
    }

    private static PointerButtons ToButtons(int buttons) =>
        ((buttons & 1) != 0 ? PointerButtons.Left : 0) | ((buttons & 2) != 0 ? PointerButtons.Right : 0) | ((buttons & 4) != 0 ? PointerButtons.Middle : 0);

    private void Present(PixelBuffer frame, IReadOnlyList<PixelRect> changed)
    {
        if (_screen.IsWatched)
        {
            foreach (PixelRect area in changed)
            {
                _screen.Present(frame.Pixels, new ScreenArea(area.X, area.Y, area.Width, area.Height));
            }
        }
    }

    /// <summary>The browser draws the mouse itself, so it moves without a delay.</summary>
    private void ShowPointer() => _screen.SetCursor(_host.PointerType switch
    {
        StandardCursorType.None => "none",
        StandardCursorType.Ibeam => "text",
        StandardCursorType.Cross => "crosshair",
        StandardCursorType.Hand => "pointer",
        StandardCursorType.Wait => "wait",
        StandardCursorType.AppStarting => "progress",
        StandardCursorType.Help => "help",
        StandardCursorType.No => "not-allowed",
        StandardCursorType.SizeAll => "move",
        StandardCursorType.SizeWestEast or StandardCursorType.LeftSide or StandardCursorType.RightSide => "ew-resize",
        StandardCursorType.SizeNorthSouth or StandardCursorType.TopSide or StandardCursorType.BottomSide => "ns-resize",
        StandardCursorType.TopLeftCorner or StandardCursorType.BottomRightCorner => "nwse-resize",
        StandardCursorType.TopRightCorner or StandardCursorType.BottomLeftCorner => "nesw-resize",
        _ => "default",
    });

    private async void SendClipboard()
    {
        if (!_isPasting && _screen.IsWatched && await _host.GetClipboardTextAsync() is { } text)
        {
            _screen.SetClipboard(text);
        }
    }
}
