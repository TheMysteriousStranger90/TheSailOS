using System.Runtime.InteropServices;
using Cosmos.Build.API.Attributes;
using Internal.Runtime;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Arrays and texts for which there is no memory. Cosmos 3.0.105 gives a null pointer then, which the caller takes for an
/// array: the kernel stops with a page fault. It also counts the size in 32 bits, so that a huge array becomes a small one
/// that is written far beyond its end. In .NET both are exceptions, and whoever has asked for too much can go on.
/// </summary>
[Plug("Cosmos.Kernel.Core.Runtime.Memory")]
internal static unsafe partial class ArrayMemoryPlug
{
    /// <summary>For something smaller nobody looks how much memory is left.</summary>
    private const ulong Large = 1024 * 1024;

    /// <summary>For the head of the array, and for rounding up.</summary>
    private const ulong Head = 64;

    [PlugMember]
    public static void* RhpNewArray(MethodTable* pMT, int length) => Allocate(pMT, length);

    [PlugMember]
    public static void* RhpNewArrayFast(MethodTable* pMT, int length) => Allocate(pMT, length);

    [PlugMember]
    public static void* RhpNewPtrArrayFast(MethodTable* pMT, int length) => Allocate(pMT, length);

    internal static void* Allocate(MethodTable* type, int length)
    {
        if (length < 0)
        {
            throw new OverflowException("An array cannot have a negative length.");
        }

        ulong size = ((ulong)length * type->ComponentSize) + Head;
        if (size < Large || MemoryReserve.HasRoomFor(size))
        {
            void* array = RhNewArray(type, length);
            if (array != null)
            {
                return array;
            }
        }

#pragma warning disable CA2201 // This is the place in .NET where it comes from.
        throw new OutOfMemoryException("There is not enough memory for this.");
#pragma warning restore CA2201
    }

    /// <summary>
    /// Goes another way in Cosmos than the methods above, but to the same place. Called by the name of its symbol: the first
    /// arrays are made before anything else of .NET works.
    /// </summary>
    [LibraryImport("*", EntryPoint = "RhNewArray")]
    [SuppressGCTransition]
    private static partial void* RhNewArray(MethodTable* type, int length);
}
