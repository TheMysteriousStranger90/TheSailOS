using TheSailOS.Core.Input;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeKeyboard : IKeyboardControl
{
    public bool IsSwitchHeld { get; set; }

    public KeyboardLayoutDefinition? Layout { get; private set; }

    public void Use(KeyboardLayoutDefinition layout) => Layout = layout;
}
