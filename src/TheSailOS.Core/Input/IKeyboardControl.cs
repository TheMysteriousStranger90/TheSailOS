namespace TheSailOS.Core.Input;

/// <summary>The keyboard of the machine.</summary>
public interface IKeyboardControl
{
    /// <summary>Whether the keys that switch the layout, Alt and Shift, are both held down.</summary>
    bool IsSwitchHeld { get; }

    void Use(KeyboardLayoutDefinition layout);
}
