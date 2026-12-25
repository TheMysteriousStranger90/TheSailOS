using Avalonia.Input;
using Cosmos.Kernel.System.Input;
using TheSailOS.AvaloniaBackend;

namespace TheSailOS.Kernel.Graphics;

/// <summary>Reads the mouse and the keyboard and passes on what changed.</summary>
internal sealed class DeviceInput(SailAvaloniaHost host, CanvasSink screen)
{
    public void Poll()
    {
        KeyModifiers modifiers = CurrentModifiers();

        screen.MovePointer(host.Frame, MouseManager.X, MouseManager.Y);
        host.Input.MovePointer(MouseManager.X, MouseManager.Y, modifiers);
        host.Input.SetLeftButton(MouseManager.LeftButton, modifiers);
        host.Input.SetRightButton(MouseManager.RightButton, modifiers);

        int scroll = MouseManager.ScrollDelta;
        if (scroll != 0)
        {
            MouseManager.ResetScrollDelta();
            host.Input.Scroll(-scroll, modifiers);
        }

        while (KeyboardManager.TryReadKey(out KeyEvent? key))
        {
            string? text = key.KeyChar == '\0' ? null : key.KeyChar.ToString();
            host.Input.PressKey(KeyMap.ToAvalonia(key.Key), ToAvalonia(key.Modifiers), text);
        }
    }

    private static KeyModifiers CurrentModifiers() =>
        (KeyboardManager.ShiftPressed ? KeyModifiers.Shift : 0)
        | (KeyboardManager.ControlPressed ? KeyModifiers.Control : 0)
        | (KeyboardManager.AltPressed ? KeyModifiers.Alt : 0);

    private static KeyModifiers ToAvalonia(ConsoleModifiers modifiers) =>
        (modifiers.HasFlag(ConsoleModifiers.Shift) ? KeyModifiers.Shift : 0)
        | (modifiers.HasFlag(ConsoleModifiers.Control) ? KeyModifiers.Control : 0)
        | (modifiers.HasFlag(ConsoleModifiers.Alt) ? KeyModifiers.Alt : 0);
}
