namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// The codes of keys that exist twice. A keyboard marks the arrows and their neighbours, so that they differ from the same
/// keys on the number pad. Cosmos 3.0.105 drops the mark, and with Num Lock on the arrows typed digits. It has a code of
/// its own only for the right Alt key; here the others get one too, from the range that no key uses.
/// </summary>
public static class ExtendedKeys
{
    /// <summary>The / of the number pad. The same code as in later versions of Cosmos.</summary>
    public const byte Divide = 0x61;

    /// <summary>From the 7 of the number pad, which is Home too, to its dot, which is Delete.</summary>
    private const byte FirstShared = 0x47;
    private const byte LastShared = 0x53;
    private const byte FirstOwn = 0x62;

    /// <summary>The code of a key that is no part of the number pad.</summary>
    /// <param name="shared">The code it shares with a key there.</param>
    public static byte Get(byte shared) => (byte)(shared - FirstShared + FirstOwn);

    /// <summary>What a marked code of a PS/2 keyboard stands for.</summary>
    /// <returns>0 for what is no key.</returns>
    internal static byte Translate(byte code) => code switch
    {
        >= FirstShared and <= LastShared => Get(code),
        0x35 => Divide,
        0x38 => 0x60, // the right Alt key, as in Cosmos

        // With Num Lock on, a keyboard puts a Shift that nobody presses around the arrows. And Print Screen would be a star.
        0x2A or 0x36 or 0x37 => 0,
        _ => code,
    };
}
