using System.Runtime.CompilerServices;
using Cosmos.Build.API.Attributes;
using Cosmos.Kernel.Drivers.Ps2.Input.Ps2Keyboard;
using Cosmos.Kernel.HAL.Devices.Input;

namespace TheSailOS.Kernel.Plugs;

/// <summary>Lets the arrows of a PS/2 keyboard keep their mark, see <see cref="ExtendedKeys"/>. Look whether it is still needed after an update.</summary>
[Plug("Cosmos.Kernel.Drivers.Ps2.Input.Ps2Keyboard.Ps2KeyboardState")]
internal static class Ps2KeyboardPlug
{
    private const byte Mark = 0xE0;
    private const byte Released = 0x80;

    /// <summary>A computer has only one keyboard of this kind.</summary>
    private static bool s_isMarked;

    /// <summary>Takes the next byte of the keyboard. Runs in an interrupt.</summary>
    [PlugMember]
    private static void Decode(Ps2KeyboardState aThis, byte value)
    {
        if (value == Mark)
        {
            s_isMarked = true;
            return;
        }

        // Neither is a key: an error of the keyboard.
        if (value is 0x00 or 0xFF)
        {
            return;
        }

        byte code = (byte)(value & ~Released);
        code = s_isMarked ? ExtendedKeys.Translate(code) : code;
        s_isMarked = false;
        if (code != 0)
        {
            GetSink(aThis)?.Report(code, (value & Released) != 0);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Sink")]
    private static extern KeyboardSink? GetSink(
        [UnsafeAccessorType("Cosmos.Kernel.Drivers.Ps2.Input.Ps2Keyboard.Ps2KeyboardState, Cosmos.Kernel.Drivers")] object state);
}
