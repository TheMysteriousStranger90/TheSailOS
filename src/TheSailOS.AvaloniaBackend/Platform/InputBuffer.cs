using Avalonia.Input;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>
/// Collects what the mouse and the keyboard do while the screen is being drawn, so that nothing is lost during a
/// slow frame. One thread watches the devices, the UI thread takes the events.
/// </summary>
public sealed class InputBuffer
{
    private readonly Lock _lock = new();
    private List<InputEvent> _events = [];
    private List<InputEvent> _taken = [];
    private int _x;
    private int _y;
    private PointerButtons _buttons;
    private KeyModifiers _modifiers;
    private volatile bool _isLeftHanded;
    private volatile bool _isScrollReversed;

    /// <summary>The right button does what the left one usually does.</summary>
    public bool IsLeftHanded
    {
        get => _isLeftHanded;
        set => _isLeftHanded = value;
    }

    /// <summary>The content follows the wheel.</summary>
    public bool IsScrollReversed
    {
        get => _isScrollReversed;
        set => _isScrollReversed = value;
    }

    /// <summary>Reports the state of the mouse. Only changes become events.</summary>
    public void SetPointer(int x, int y, PointerButtons buttons, KeyModifiers modifiers)
    {
        if (IsLeftHanded)
        {
            buttons = (buttons & PointerButtons.Middle)
                | (buttons.HasFlag(PointerButtons.Left) ? PointerButtons.Right : 0)
                | (buttons.HasFlag(PointerButtons.Right) ? PointerButtons.Left : 0);
        }

        lock (_lock)
        {
            if (x == _x && y == _y && buttons == _buttons)
            {
                return;
            }

            var added = new InputEvent(InputEventKind.Pointer, Environment.TickCount64, modifiers, x, y, buttons);

            // Of several movements in a row only the last one matters.
            bool isMovement = buttons == _buttons && _events is [.., { Kind: InputEventKind.Pointer } last] && last.Buttons == buttons;
            if (isMovement && _events.Count > 1 && _events[^2] is { Kind: InputEventKind.Pointer } before && before.Buttons == buttons)
            {
                _events[^1] = added;
            }
            else
            {
                _events.Add(added);
            }

            (_x, _y, _buttons) = (x, y, buttons);
        }
    }

    /// <param name="lines">Positive scrolls towards the top of the content.</param>
    /// <param name="modifiers">The keys held down.</param>
    public void Scroll(int lines, KeyModifiers modifiers)
    {
        lines = IsScrollReversed ? -lines : lines;
        lock (_lock)
        {
            if (_events is [.., { Kind: InputEventKind.Scroll } last] && last.Modifiers == modifiers)
            {
                _events[^1] = last with { Lines = last.Lines + lines };
            }
            else
            {
                _events.Add(new InputEvent(InputEventKind.Scroll, Environment.TickCount64, modifiers, Lines: lines));
            }
        }
    }

    /// <summary>Reports which of Shift, Control and Alt are held down. Only changes become events.</summary>
    public void SetModifiers(KeyModifiers modifiers)
    {
        lock (_lock)
        {
            if (modifiers != _modifiers)
            {
                _modifiers = modifiers;
                _events.Add(new InputEvent(InputEventKind.Modifiers, Environment.TickCount64, modifiers));
            }
        }
    }

    /// <summary>
    /// Reports a key. Shift, Control and Alt may have been pressed and released again since the last look at them; the key
    /// still knows them. Without that nobody would see that Alt was released after Alt+Tab.
    /// </summary>
    public void PressKey(Key key, KeyModifiers modifiers, string? text)
    {
        lock (_lock)
        {
            SetModifiers(modifiers);
            _events.Add(new InputEvent(InputEventKind.Key, Environment.TickCount64, modifiers, Key: key, Text: text));
        }
    }

    /// <summary>Passes everything collected so far on. Call it on the UI thread.</summary>
    public void DispatchTo(InputRouter router)
    {
        ArgumentNullException.ThrowIfNull(router);

        foreach (InputEvent item in Take())
        {
            router.Time = item.Time;
            switch (item.Kind)
            {
                case InputEventKind.Pointer:
                    router.MovePointer(item.X, item.Y, item.Modifiers);
                    router.SetLeftButton(item.Buttons.HasFlag(PointerButtons.Left), item.Modifiers);
                    router.SetRightButton(item.Buttons.HasFlag(PointerButtons.Right), item.Modifiers);
                    router.SetMiddleButton(item.Buttons.HasFlag(PointerButtons.Middle), item.Modifiers);
                    break;
                case InputEventKind.Scroll:
                    router.Scroll(item.Lines, item.Modifiers);
                    break;
                case InputEventKind.Modifiers:
                    router.SetModifiers(item.Modifiers);
                    break;
                case InputEventKind.Key:
                    router.PressKey(item.Key, item.Modifiers, item.Text);
                    break;
            }
        }

        router.Time = null;
    }

    /// <summary>The events since the last call. The list is used again at the next one.</summary>
    internal IReadOnlyList<InputEvent> Take()
    {
        lock (_lock)
        {
            _taken.Clear();
            (_events, _taken) = (_taken, _events);
            return _taken;
        }
    }
}
