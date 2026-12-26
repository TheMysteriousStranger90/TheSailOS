#pragma warning disable IDE0130 // The name has to be the one of Cosmos.
namespace Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo;
#pragma warning restore IDE0130

/// <summary>Stands for the type of the same name in Cosmos: a place of a method that may hold a reference. See <see cref="AllocContext"/>.</summary>
internal struct GcSlotDesc
{
    public uint RegisterNumber;

    /// <summary>In bytes.</summary>
    public int SpOffset;

    /// <summary>What the offset counts from.</summary>
    public int StackBase;
    public int Flags;
    public bool IsRegister;
}
