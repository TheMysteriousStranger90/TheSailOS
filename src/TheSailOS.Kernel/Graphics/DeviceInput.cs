using Avalonia.Input;
using Cosmos.Kernel.System.Input;
using TheSailOS.AvaloniaBackend;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Processes;
using TheSailOS.Kernel.Plugs;

namespace TheSailOS.Kernel.Graphics;

/// <summary>
/// Watches the mouse and the keyboard on a thread of its own, because Cosmos knows only which buttons are down now:
/// a click during a slow frame would be lost. The buttons are noted as soon as the mouse reports them, because even
/// this thread may have to wait longer than a click takes, for example for the garbage collector.
/// </summary>
internal sealed class DeviceInput
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(5);

    private readonly InputBuffer _events = new();
    private readonly ButtonLog _buttons = new();

    /// <summary>Follows how a user likes the mouse.</summary>
    public void Use(DesktopPreferences preferences)
    {
        MouseManager.Sensitivity = preferences.MouseSpeed / 100f;
        _events.IsLeftHanded = preferences.IsLeftHanded;
        _events.IsScrollReversed = preferences.IsScrollReversed;
    }

    /// <summary>Runs until <paramref name="process"/> is cancelled.</summary>
    public void Watch(SailProcess process)
    {
        MouseReports.Arrived = RecordButtons;
        try
        {
            do
            {
                // The devices belong to the console that is shown.
                if (CanvasSink.IsVisible)
                {
                    ReadDevices();
                }
                else
                {
                    // What was clicked over a text console must not reach the desktop when it comes back.
                    _buttons.Clear();
                    MouseManager.ResetScrollDelta();
                }
            }
            while (process.Sleep(s_interval));
        }
        finally
        {
            MouseReports.Arrived = null;
        }
    }

    /// <summary>Passes the events on. Called on the UI thread.</summary>
    public void Dispatch(SailAvaloniaHost host, CanvasSink screen)
    {
        screen.MovePointer(host.Frame, host.PointerShape, MouseManager.X, MouseManager.Y);
        _events.DispatchTo(host.Input);
    }

    private static PointerButtons ReadButtons() =>
        (MouseManager.LeftButton ? PointerButtons.Left : 0)
        | (MouseManager.RightButton ? PointerButtons.Right : 0)
        | (MouseManager.MiddleButton ? PointerButtons.Middle : 0);

    /// <summary>Runs in an interrupt: nothing here may wait or make objects.</summary>
    private void RecordButtons() => _buttons.Record(MouseManager.X, MouseManager.Y, ReadButtons());

    private void ReadDevices()
    {
        KeyModifiers modifiers = (KeyboardManager.ShiftPressed ? KeyModifiers.Shift : 0)
            | (KeyboardManager.ControlPressed ? KeyModifiers.Control : 0)
            | (KeyboardManager.AltPressed ? KeyModifiers.Alt : 0);
        _events.SetModifiers(modifiers);
        while (_buttons.TryTake(out (int X, int Y, PointerButtons Buttons) change))
        {
            _events.SetPointer(change.X, change.Y, change.Buttons, modifiers);
        }

        _events.SetPointer(MouseManager.X, MouseManager.Y, ReadButtons(), modifiers);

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
