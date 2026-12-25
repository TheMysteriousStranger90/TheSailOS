#pragma warning disable IDE0130 // The name has to be the one of Cosmos.
namespace Cosmos.Kernel.Core.Memory.GarbageCollector;
#pragma warning restore IDE0130

/// <summary>
/// Stands for the type of the same name in Cosmos, which is internal. The patcher compares names, and the fields
/// have to be in the same order.
/// </summary>
internal unsafe struct AllocContext
{
    /// <summary>Where the next object goes.</summary>
    public byte* AllocPtr;

    /// <summary>The end of the piece of memory.</summary>
    public byte* AllocLimit;
}
