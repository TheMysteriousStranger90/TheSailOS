using Cosmos.Build.API.Attributes;
using Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// The collector reads for each method on a stack where its references are. Cosmos 3.0.105 has room for 256 places. In a
/// larger method, such as one that builds a view from XAML, it searched the stack only and missed what was in registers:
/// objects in use were freed, and the kernel crashed. Here large methods get a larger table. Look whether it is still
/// needed after an update.
/// </summary>
[Plug("Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo.GcSlotTable")]
internal static unsafe class GcSlotTablePlug
{
    [PlugMember]
    public static void DecodeSlotTable(ref GcSlotTable aThis, ref GcInfoBitStreamReader reader, GcSlotDesc* buffer, uint capacity) =>
        SlotTableDecoder.Decode(ref aThis, ref reader, buffer, capacity);
}
