using System.Runtime.CompilerServices;

namespace TheSailOS.Kernel.Hardware;

/// <summary>
/// Checks at the start that memory is given out clean. Cosmos 3.0.105 leaves the header of a dead object in it, and a
/// new object at that place would share its lock with a stranger; TheSailOS.Kernel.Plugs repairs that. A repair that
/// no longer fits after an update of Cosmos would go unnoticed for hours, so it is tried out.
/// </summary>
internal static class HeapCheck
{
    private const int Objects = 20_000;

    /// <returns>How many new objects were not clean.</returns>
    public static int CountUncleanObjects()
    {
        LeaveMarkedObjects();
        GC.Collect();

        int unclean = 0;
        for (int i = 0; i < Objects; i++)
        {
            // Nobody has locked this object or asked for its hash code yet, so its header has to be empty.
            if (GetHeader(new byte[40 + (i % 5 * 200)]) != 0)
            {
                unclean++;
            }
        }

        return unclean;
    }

    /// <summary>The four bytes before an object, where .NET keeps its lock and its hash code.</summary>
    private static unsafe int GetHeader(object value)
    {
        int* address = (int*)Unsafe.As<object, nint>(ref value);
        return address[-1];
    }

    /// <summary>Not inlined, so that no register keeps one of the objects alive.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LeaveMarkedObjects()
    {
        for (int i = 0; i < Objects; i++)
        {
            RuntimeHelpers.GetHashCode(new byte[40 + (i % 7 * 100)]);
        }
    }
}
