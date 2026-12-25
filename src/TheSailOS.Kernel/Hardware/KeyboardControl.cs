using Cosmos.Kernel.System.Input;
using TheSailOS.Core.Input;

namespace TheSailOS.Kernel.Hardware;

/// <summary>Gives Cosmos the layouts of the system.</summary>
internal sealed class KeyboardControl : IKeyboardControl
{
    private readonly Dictionary<string, SailKeyboardLayout> _layouts = [];

    public bool IsSwitchHeld => KeyboardManager.AltPressed && KeyboardManager.ShiftPressed;

    public void Use(KeyboardLayoutDefinition layout)
    {
        if (!_layouts.TryGetValue(layout.Code, out SailKeyboardLayout? adapter))
        {
            adapter = new SailKeyboardLayout(layout);
            _layouts.Add(layout.Code, adapter);
        }

        KeyboardManager.SetLayout(adapter);
        SerialLog.WriteLine($"keyboard {layout.Code}");
    }
}
