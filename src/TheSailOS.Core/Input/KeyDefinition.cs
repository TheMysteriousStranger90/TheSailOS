namespace TheSailOS.Core.Input;

/// <summary>What one key types.</summary>
/// <param name="ScanCode">The place of the key, the same on every keyboard.</param>
/// <param name="Normal">Without other keys.</param>
/// <param name="Shifted">With Shift.</param>
/// <param name="Third">With the right Alt key, or <c>'\0'</c>.</param>
/// <param name="ThirdShifted">With the right Alt key and Shift, or <c>'\0'</c>.</param>
public readonly record struct KeyDefinition(byte ScanCode, char Normal, char Shifted, char Third = '\0', char ThirdShifted = '\0')
{
    /// <summary>Caps Lock works on letters only.</summary>
    public bool IsLetter => char.IsLetter(Normal) && char.ToUpperInvariant(Normal) == Shifted;
}
