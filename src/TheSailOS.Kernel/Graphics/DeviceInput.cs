using Avalonia.Input;
using Cosmos.Kernel.System.Input;
using TheSailOS.AvaloniaBackend;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.Core.Processes;

namespace TheSailOS.Kernel.Graphics;

/// <summary>
/// Watches the mouse and the keyboard on a thread of its own, because Cosmos knows only which buttons are down now:
/// a click during a slow frame would be lost.
/// </summary>
internal sealed class DeviceInput
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(5);

    private readonly InputBuffer _events = new();

    /// <summary>Runs until <paramref name="process"/> is cancelled.</summary>
    public void Watch(SailProcess process)
    {
        do
        {
            // The devices belong to the console that is shown.
            if (CanvasSink.IsVisible)
            {
                ReadDevices();
            }
        }
        while (process.Sleep(s_interval));
    }

    /// <summary>Passes the events on. Called on the UI thread.</summary>
    public void Dispatch(SailAvaloniaHost host, CanvasSink screen)
    {
        screen.MovePointer(host.Frame, host.PointerShape, MouseManager.X, MouseManager.Y);
        _events.DispatchTo(host.Input);
    }

    private void ReadDevices()
    {
        KeyModifiers modifiers = (KeyboardManager.ShiftPressed ? KeyModifiers.Shift : 0)
            | (KeyboardManager.ControlPressed ? KeyModifiers.Control : 0)
            | (KeyboardManager.AltPressed ? KeyModifiers.Alt : 0);
        PointerButtons buttons = (MouseManager.LeftButton ? PointerButtons.Left : 0)
            | (MouseManager.RightButton ? PointerButtons.Right : 0)
            | (MouseManager.MiddleButton ? PointerButtons.Middle : 0);
        _events.SetModifiers(modifiers);
        _events.SetPointer(MouseManager.X, MouseManager.Y, buttons, modifiers);

        int scroll = MouseManager.ScrollDelta;
        if (scroll != 0)
        {
            MouseManager.ResetScrollDelta();
            _events.Scroll(-scroll, modifiers);
        }

        while (KeyboardManager.TryReadKey(out KeyEvent? key))
        {
            _events.PressKey(KeyMap.ToAvalonia(key.Key), ToAvalonia(key.Modifiers), key.KeyChar == '\0' ? null : key.KeyChar.ToString());
        }
    }

    private static KeyModifiers ToAvalonia(ConsoleModifiers modifiers) =>
        (modifiers.HasFlag(ConsoleModifiers.Shift) ? KeyModifiers.Shift : 0)
        | (modifiers.HasFlag(ConsoleModifiers.Control) ? KeyModifiers.Control : 0)
        | (modifiers.HasFlag(ConsoleModifiers.Alt) ? KeyModifiers.Alt : 0);
}
