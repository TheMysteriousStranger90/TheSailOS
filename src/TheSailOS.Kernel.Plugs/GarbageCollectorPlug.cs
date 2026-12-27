using System.Runtime.CompilerServices;
using Cosmos.Build.API.Attributes;
using Cosmos.Kernel.Core.Memory.GarbageCollector;

namespace TheSailOS.Kernel.Plugs;

/// <summary>Repairs the memory management of Cosmos 3.0.105. Look whether it is still needed after an update.</summary>
[Plug("Cosmos.Kernel.Core.Memory.GarbageCollector.GarbageCollector")]
internal static unsafe class GarbageCollectorPlug
{
    private const string Collector = "Cosmos.Kernel.Core.Memory.GarbageCollector.GarbageCollector, Cosmos.Kernel.Core";

    /// <summary>What is larger gets a piece of its own.</summary>
    private const uint LargestShared = 8192;

    /// <summary>The last bytes of a piece. The second half belongs to the object behind it, as its header.</summary>
    private const uint SlotSize = 8;

    /// <summary>The smallest rest that can be used again, together with the slot.</summary>
    private const uint SmallestRest = 24 + SlotSize;

    /// <summary>
    /// Gives a thread a piece of memory for its next objects. .NET keeps the lock and the hash code of an object in
    /// the four bytes before it. For the first object of a piece they lie outside of what was cleared, so it got
    /// those of the object that died there: two objects shared a lock, and in the end Monitor.Enter failed for good.
    /// </summary>
    /// <remarks>
    /// Large objects also have to leave something for the small ones, whose place nobody checks: without it a text that
    /// grows until the memory is full would stop the kernel. For a large one the caller gets an exception.
    /// </remarks>
    [PlugMember]
    private static bool SetupTlab(ref AllocContext ac, void* buffer, uint bufferSize)
    {
        ((uint*)buffer)[-1] = 0;
        ac.AllocPtr = (byte*)buffer;
        ac.AllocLimit = (byte*)buffer + bufferSize;
        if (bufferSize > LargestShared && MemoryReserve.IsTouched)
        {
            // Cosmos has taken it already. Without giving it back, each refusal would make the memory smaller for good.
            StampUnusedTlab(ref ac);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Takes back what a thread has not used of its piece. Cosmos cleared a small rest completely, and with it the
    /// header of the first object in the next piece, which may belong to another thread and be in use: it lost its
    /// hash code, so that no dictionary could find it, or its lock.
    /// </summary>
    [PlugMember]
    private static void StampUnusedTlab(ref AllocContext ac)
    {
        byte* start = ac.AllocPtr;
        byte* end = ac.AllocLimit;
        ac.AllocPtr = null;
        ac.AllocLimit = null;

        // The end before the start would be a mistake of Cosmos, which drops the piece then too.
        if (start == null || end <= start)
        {
            return;
        }

        uint rest = (uint)(end - start);
        if (rest >= SmallestRest)
        {
            // Leaves the slot alone, as after a collection.
            FlushFreeRun(null, start, rest);
            return;
        }

        for (ulong* place = (ulong*)start; place < (ulong*)(end - SlotSize); place++)
        {
            *place = 0;
        }

        if (rest >= SlotSize)
        {
            SanitizeReservedHeaderSlot(null, end - SlotSize);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
    private static extern void FlushFreeRun([UnsafeAccessorType(Collector)] object? type, byte* start, uint size);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
    private static extern void SanitizeReservedHeaderSlot([UnsafeAccessorType(Collector)] object? type, byte* slot);
}
