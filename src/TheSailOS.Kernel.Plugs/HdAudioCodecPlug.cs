using System.Runtime.CompilerServices;
using Cosmos.Build.API.Attributes;
using Cosmos.Kernel.HAL.DriverKit;
using Cosmos.Kernel.HAL.DriverKit.Resources;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// The sound card of VMware puts its command ring back at once and never shows the bit that says so. Cosmos 3.0.105 waited
/// for this bit and gave the card up. Here the driver goes on, as Linux does: the reset of the whole controller right
/// before has put the ring back anyway. Look whether it is still needed after an update.
/// </summary>
[Plug("Cosmos.Kernel.Drivers.Pci.Audio.HdAudio.HdAudioCodec")]
internal static class HdAudioCodecPlug
{
    private const string Codec = "Cosmos.Kernel.Drivers.Pci.Audio.HdAudio.HdAudioCodec, Cosmos.Kernel.Drivers";
    private const ulong CorbReadPointer = 0x4A;
    private const int ResetBit = 1 << 15;
    private const int Polls = 100;
    private const int PollMicroseconds = 10;

    /// <summary>Waits until the bit of the reset is set or cleared.</summary>
    [PlugMember]
    private static bool PollCorbReadPointer(object aThis, bool set)
    {
        RegisterWindow registers = GetRegisters(aThis);
        for (int i = 0; i < Polls; i++)
        {
            if (((registers.Read16(CorbReadPointer) & ResetBit) != 0) == set)
            {
                return true;
            }

            GetBinding(aThis).Delay(PollMicroseconds);
        }

        return set;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_registers")]
    private static extern ref RegisterWindow GetRegisters([UnsafeAccessorType(Codec)] object codec);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_binding")]
    private static extern ref DeviceBinding GetBinding([UnsafeAccessorType(Codec)] object codec);
}
