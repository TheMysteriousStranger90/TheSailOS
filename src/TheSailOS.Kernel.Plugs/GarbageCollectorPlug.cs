using Cosmos.Build.API.Attributes;
using Cosmos.Kernel.Core.Memory.GarbageCollector;

namespace TheSailOS.Kernel.Plugs;

/// <summary>Repairs the memory management of Cosmos 3.0.105. Look whether it is still needed after an update.</summary>
[Plug("Cosmos.Kernel.Core.Memory.GarbageCollector.GarbageCollector")]
internal static unsafe class GarbageCollectorPlug
{
    /// <summary>
    /// Gives a thread a piece of memory for its next objects. .NET keeps the lock and the hash code of an object in
    /// the four bytes before it. For the first object of a piece they lie outside of what was cleared, so it got
    /// those of the object that died there: two objects shared a lock, and in the end Monitor.Enter failed for good.
    /// </summary>
    [PlugMember]
    private static bool SetupTlab(ref AllocContext ac, void* buffer, uint bufferSize)
    {
        ((uint*)buffer)[-1] = 0;
        ac.AllocPtr = (byte*)buffer;
        ac.AllocLimit = (byte*)buffer + bufferSize;
        return true;
    }
}
