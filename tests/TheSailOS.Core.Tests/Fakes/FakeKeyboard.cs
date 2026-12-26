using TheSailOS.Core.Input;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeKeyboard : IKeyboardControl
{
    private bool _isPressed;

    /// <summary>Somebody presses Alt and Shift.</summary>
    public void PressSwitch() => _isPressed = true;

    public bool TakeSwitch()
    {
        bool wasPressed = _isPressed;
        _isPressed = false;
        return wasPressed;
    }

    public KeyboardLayoutDefinition? Layout { get; private set; }

    public void Use(KeyboardLayoutDefinition layout) => Layout = layout;
}
