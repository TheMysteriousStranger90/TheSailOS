using Cosmos.Build.API.Attributes;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Bitmaps that can be written tell the collector about memory outside of its heap. Cosmos 3.0.105 has nothing that
/// could use this, and without these methods the kernel does not link. In Cosmos all memory belongs to one heap.
/// </summary>
[Plug("System.GC")]
internal static class MemoryPressurePlug
{
    [PlugMember]
    public static void AddMemoryPressure(long bytesAllocated)
    {
    }

    [PlugMember]
    public static void RemoveMemoryPressure(long bytesAllocated)
    {
    }
}
