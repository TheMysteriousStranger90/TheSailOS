namespace TheSailOS.Core.Input;

/// <summary>The keyboard of the machine.</summary>
public interface IKeyboardControl
{
    /// <summary>
    /// Whether the keys that switch the layout, Alt and Shift, were pressed together since the last call. Holding them
    /// counts once.
    /// </summary>
    bool TakeSwitch();

    void Use(KeyboardLayoutDefinition layout);
}
