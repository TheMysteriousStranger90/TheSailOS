#pragma warning disable IDE0130 // The name has to be the one of Cosmos.
namespace Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo;
#pragma warning restore IDE0130

/// <summary>Stands for the type of the same name in Cosmos. See <see cref="AllocContext"/>.</summary>
internal unsafe struct GcSlotTable
{
    public GcSlotDesc* Slots;
    public uint Capacity;
    public uint SlotCount;
    public uint RegisterCount;
    public uint UntrackedCount;
    public bool IsOverflowed;
}
