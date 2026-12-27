using Cosmos.Kernel.System.Input;
using TheSailOS.Core.Input;
using TheSailOS.Kernel.Plugs;

namespace TheSailOS.Kernel.Hardware;

/// <summary>
/// A layout as Cosmos wants it: the typing keys from the definition, the others the same for all. The meaning of a
/// key in shortcuts depends on its place only, so Ctrl+C is the same key in every language.
/// </summary>
internal sealed class SailKeyboardLayout : KeyboardLayout
{
    /// <summary>The code Cosmos gives the right Alt key.</summary>
    private const byte RightAlt = 0x60;

    private static readonly Dictionary<byte, Key> s_typingKeys = new()
    {
        [0x29] = Key.Backquote, [0x02] = Key.D1, [0x03] = Key.D2, [0x04] = Key.D3, [0x05] = Key.D4, [0x06] = Key.D5, [0x07] = Key.D6,
        [0x08] = Key.D7, [0x09] = Key.D8, [0x0A] = Key.D9, [0x0B] = Key.D0, [0x0C] = Key.Minus, [0x0D] = Key.Equal,
        [0x10] = Key.Q, [0x11] = Key.W, [0x12] = Key.E, [0x13] = Key.R, [0x14] = Key.T, [0x15] = Key.Y, [0x16] = Key.U, [0x17] = Key.I,
        [0x18] = Key.O, [0x19] = Key.P, [0x1A] = Key.LBracket, [0x1B] = Key.RBracket,
        [0x1E] = Key.A, [0x1F] = Key.S, [0x20] = Key.D, [0x21] = Key.F, [0x22] = Key.G, [0x23] = Key.H, [0x24] = Key.J, [0x25] = Key.K,
        [0x26] = Key.L, [0x27] = Key.Semicolon, [0x28] = Key.Apostrophe, [0x2B] = Key.Backslash,
        [0x2C] = Key.Z, [0x2D] = Key.X, [0x2E] = Key.C, [0x2F] = Key.V, [0x30] = Key.B, [0x31] = Key.N, [0x32] = Key.M,
        [0x33] = Key.Comma, [0x34] = Key.Period, [0x35] = Key.Slash, [0x56] = Key.OEM5,
    };

    private readonly KeyMapping[] _mappings;

    public SailKeyboardLayout(KeyboardLayoutDefinition definition) =>
        _mappings = [.. definition.Keys.Select(ToMapping), .. CreateCommonKeys()];

    /// <summary>May run in an interrupt, so everything is made before.</summary>
    protected override void InitializeKeys()
    {
        foreach (KeyMapping mapping in _mappings)
        {
            Keys.Add(mapping);
        }
    }

    private static KeyMapping ToMapping(KeyDefinition key) => new(
        key.ScanCode,
        normal: key.Normal,
        shift: key.Shifted,
        numLock: key.Normal,
        capsLock: key.IsLetter ? key.Shifted : key.Normal,
        shiftCapsLock: key.IsLetter ? key.Normal : key.Shifted,
        shiftNumLock: key.Shifted,
        ctrlAlt: key.Third,
        ctrlAltShift: key.ThirdShifted,
        s_typingKeys[key.ScanCode]);

    private static IEnumerable<KeyMapping> CreateCommonKeys() =>
    [
        new(0x00, Key.NoName),
        new(0x01, Key.Escape),
        new(0x0E, Key.Backspace),
        new(0x0F, '\t', Key.Tab),
        new(0x1C, Key.Enter),
        new(0x1D, Key.LCtrl),
        new(0x2A, Key.LShift),
        new(0x36, Key.RShift),
        new(0x37, '*', Key.NumMultiply),
        new(0x38, Key.LAlt),
        new(RightAlt, Key.AltGr),
        new(0x39, ' ', Key.Spacebar),
        new(0x3A, Key.CapsLock),
        new(0x3B, Key.F1),
        new(0x3C, Key.F2),
        new(0x3D, Key.F3),
        new(0x3E, Key.F4),
        new(0x3F, Key.F5),
        new(0x40, Key.F6),
        new(0x41, Key.F7),
        new(0x42, Key.F8),
        new(0x43, Key.F9),
        new(0x44, Key.F10),
        new(0x57, Key.F11),
        new(0x58, Key.F12),
        new(0x45, Key.NumLock),
        new(0x46, Key.ScrollLock),
        new(0x47, '7', Key.Home, Key.Num7),
        new(0x48, '8', Key.UpArrow, Key.Num8),
        new(0x49, '9', Key.PageUp, Key.Num9),
        new(0x4A, '-', Key.NumMinus),
        new(0x4B, '4', Key.LeftArrow, Key.Num4),
        new(0x4C, '5', Key.Num5, Key.Num5),
        new(0x4D, '6', Key.RightArrow, Key.Num6),
        new(0x4E, '+', Key.NumPlus),
        new(0x4F, '1', Key.End, Key.Num1),
        new(0x50, '2', Key.DownArrow, Key.Num2),
        new(0x51, '3', Key.PageDown, Key.Num3),
        new(0x52, '0', Key.Insert, Key.Num0),
        new(0x53, '.', Key.Delete, Key.NumPeriod),

        // The same keys beside the number pad: Num Lock is not about them.
        new(ExtendedKeys.Get(0x47), Key.Home),
        new(ExtendedKeys.Get(0x48), Key.UpArrow),
        new(ExtendedKeys.Get(0x49), Key.PageUp),
        new(ExtendedKeys.Get(0x4B), Key.LeftArrow),
        new(ExtendedKeys.Get(0x4D), Key.RightArrow),
        new(ExtendedKeys.Get(0x4F), Key.End),
        new(ExtendedKeys.Get(0x50), Key.DownArrow),
        new(ExtendedKeys.Get(0x51), Key.PageDown),
        new(ExtendedKeys.Get(0x52), Key.Insert),
        new(ExtendedKeys.Get(0x53), Key.Delete),
        new(ExtendedKeys.Divide, '/', Key.NumDivide),
        new(0x5B, Key.LWin),
        new(0x5C, Key.RWin),
    ];
}
