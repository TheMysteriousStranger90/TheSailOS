using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>Turns what the devices report into the input events of Avalonia. Call it on the UI thread.</summary>
public sealed class InputRouter
{
    private readonly TopLevelImpl _topLevel;
    private readonly IKeyboardDevice _keyboard;
    private readonly IMouseDevice _mouse;
    private Point _position;
    private RawInputModifiers _buttons;
    private KeyModifiers _modifiers;

    private static readonly (KeyModifiers Modifier, Key Key)[] s_modifierKeys =
        [(KeyModifiers.Shift, Key.LeftShift), (KeyModifiers.Control, Key.LeftCtrl), (KeyModifiers.Alt, Key.LeftAlt)];

    internal InputRouter(TopLevelImpl topLevel, IKeyboardDevice keyboard, IMouseDevice mouse)
    {
        _topLevel = topLevel;
        _keyboard = keyboard;
        _mouse = mouse;
    }

    /// <summary>When the next events happened, in the time of <see cref="Environment.TickCount64"/>; now if not set.</summary>
    public long? Time { get; set; }

    /// <summary>
    /// Lets the UI finish its layout and jobs. After a slow frame many events come at once, and what is typed right after
    /// a menu was opened belongs to the menu, which gets the focus only with its layout.
    /// </summary>
    internal Action? Settle { get; set; }

    /// <summary>Draws a frame. Avalonia finds the control below the mouse in what was drawn last.</summary>
    internal Action? Draw { get; set; }

    /// <summary>Something has happened since the last <see cref="Settle"/> that may open, close or move something. Typed text does not.</summary>
    private bool _isUnsettled;

    /// <summary>The same since the last click. A frame alone does not end it: the change may still wait for its turn.</summary>
    private bool _isUndrawn;

    /// <param name="x">The column on the screen, in pixels.</param>
    /// <param name="y">The row on the screen, in pixels.</param>
    /// <param name="modifiers">The keys held down.</param>
    public void MovePointer(int x, int y, KeyModifiers modifiers = KeyModifiers.None)
    {
        Point position = new Point(x, y) / _topLevel.RenderScaling;
        if (position != _position)
        {
            _position = position;
            SendPointer(RawPointerEventType.Move, modifiers);
        }
    }

    public void SetLeftButton(bool isPressed, KeyModifiers modifiers = KeyModifiers.None) =>
        SetButton(RawInputModifiers.LeftMouseButton, isPressed, RawPointerEventType.LeftButtonDown, RawPointerEventType.LeftButtonUp, modifiers);

    public void SetRightButton(bool isPressed, KeyModifiers modifiers = KeyModifiers.None) =>
        SetButton(RawInputModifiers.RightMouseButton, isPressed, RawPointerEventType.RightButtonDown, RawPointerEventType.RightButtonUp, modifiers);

    public void SetMiddleButton(bool isPressed, KeyModifiers modifiers = KeyModifiers.None) =>
        SetButton(RawInputModifiers.MiddleMouseButton, isPressed, RawPointerEventType.MiddleButtonDown, RawPointerEventType.MiddleButtonUp, modifiers);

    /// <param name="lines">Positive scrolls towards the top of the content.</param>
    /// <param name="modifiers">The keys held down.</param>
    public void Scroll(int lines, KeyModifiers modifiers = KeyModifiers.None)
    {
        if (_topLevel.InputRoot is { } root)
        {
            Send(new RawMouseWheelEventArgs(_mouse, Timestamp, root, _position, new Vector(0, lines), Combine(modifiers)));
        }
    }

    /// <summary>Presses and releases Shift, Control and Alt themselves. Which side of the keyboard they are on is not known.</summary>
    public void SetModifiers(KeyModifiers modifiers)
    {
        if (_topLevel.InputRoot is not { } root)
        {
            return;
        }

        foreach ((KeyModifiers modifier, Key key) in s_modifierKeys)
        {
            if (((modifiers ^ _modifiers) & modifier) != 0)
            {
                _modifiers ^= modifier;
                RawKeyEventType type = modifiers.HasFlag(modifier) ? RawKeyEventType.KeyDown : RawKeyEventType.KeyUp;
                Send(new RawKeyEventArgs(_keyboard, Timestamp, root, type, key, Combine(_modifiers), PhysicalKey.None, null));
            }
        }
    }

    /// <summary>Presses and releases a key. The devices report presses only, so the release follows at once.</summary>
    /// <param name="key">The key.</param>
    /// <param name="modifiers">The keys held down with it.</param>
    /// <param name="text">What the key types, or <see langword="null"/>.</param>
    public void PressKey(Key key, KeyModifiers modifiers = KeyModifiers.None, string? text = null)
    {
        if (_topLevel.InputRoot is not { } root)
        {
            return;
        }

        SettleIfNeeded();
        var down = new RawKeyEventArgs(_keyboard, Timestamp, root, RawKeyEventType.KeyDown, key, Combine(modifiers), PhysicalKey.None, text);
        Send(down);

        bool isCommand = (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) is KeyModifiers.Control or KeyModifiers.Alt;
        if (!down.Handled && !isCommand && !string.IsNullOrEmpty(text) && !char.IsControl(text[0]))
        {
            Send(new RawTextInputEventArgs(_keyboard, Timestamp, root, text));
        }

        Send(new RawKeyEventArgs(_keyboard, Timestamp, root, RawKeyEventType.KeyUp, key, Combine(modifiers), PhysicalKey.None, text));
        if (isCommand || string.IsNullOrEmpty(text) || char.IsControl(text[0]))
        {
            NoteChange();
        }
    }

    private void NoteChange() => _isUnsettled = _isUndrawn = true;

    private void SettleIfNeeded()
    {
        if (_isUnsettled)
        {
            _isUnsettled = false;
            Settle?.Invoke();
        }
    }

    private ulong Timestamp => (ulong)(Time ?? Environment.TickCount64);

    private void SetButton(
        RawInputModifiers button, bool isPressed, RawPointerEventType down, RawPointerEventType up, KeyModifiers modifiers)
    {
        if (_buttons.HasFlag(button) == isPressed)
        {
            return;
        }

        if (isPressed && _isUndrawn)
        {
            _isUndrawn = false;
            _isUnsettled = false;

            // Avalonia passes a change on only after the one before was drawn, so the first frame may be an old one.
            for (int i = 0; i < 2; i++)
            {
                Settle?.Invoke();
                Draw?.Invoke();
            }
        }

        _buttons ^= button;
        SendPointer(isPressed ? down : up, modifiers);
        NoteChange();
    }

    private void SendPointer(RawPointerEventType type, KeyModifiers modifiers)
    {
        if (_topLevel.InputRoot is { } root)
        {
            Send(new RawPointerEventArgs(_mouse, Timestamp, root, type, _position, Combine(modifiers)));
        }
    }

    private void Send(RawInputEventArgs args) => _topLevel.Input?.Invoke(args);

    private RawInputModifiers Combine(KeyModifiers modifiers) => _buttons | (RawInputModifiers)modifiers;
}
