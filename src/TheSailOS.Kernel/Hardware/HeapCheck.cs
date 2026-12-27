using System.Runtime.CompilerServices;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;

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

    /// <summary>
    /// Collects while a method with very many references is running. Cosmos 3.0.105 says "slot table overflow" on the
    /// serial port if it does not see all of them, and tools/Test-Kernel.ps1 looks for that.
    /// </summary>
    /// <returns>Whether all objects are still there.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool KeepsManyReferences()
    {
        var kept = new ManyReferences();
        for (int i = 0; i < ManyReferences.Count; i++)
        {
            kept[i] = new byte[] { (byte)i };
        }

        GC.Collect();
        for (int i = 0; i < Objects; i++)
        {
            // Takes the place of what was freed by mistake.
            _ = new byte[] { 255 };
        }

        for (int i = 0; i < ManyReferences.Count; i++)
        {
            if (kept[i] is not byte[] { Length: 1 } value || value[0] != (byte)i)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Lets two threads take memory in turns, so that their pieces lie next to each other. When a thread gives back the
    /// end of its piece, Cosmos 3.0.105 also clears the header of the first object in the next one. An object without its
    /// hash code cannot be found in a dictionary any more, and one without its lock lets two threads in.
    /// </summary>
    /// <returns>How many objects have another hash code than before.</returns>
    public static int CountLostHashCodes(ProcessTable processes)
    {
        Task<int>[] halves = [CreateObjects(processes), CreateObjects(processes)];
        Task.WaitAll(halves);
        return halves.Sum(static half => half.Result);
    }

    /// <summary>
    /// Asks for more memory than there is and calls more deeply than the stack allows. The scripts of web pages do such
    /// things, and Cosmos 3.0.105 halts or works for half a minute then, instead of throwing an exception.
    /// </summary>
    /// <returns>How long it took in milliseconds, or <see langword="null"/> if something was not refused.</returns>
    public static long? RefusesTooMuch(ProcessTable processes)
    {
        var result = new TaskCompletionSource<bool>();
        long start = Environment.TickCount64;
        processes.Start("heap-check", Identity.SystemName, ProcessKind.Service, _ =>
        {
            bool isRefused = false;
            try
            {
                GC.KeepAlive(new byte[2_000_000_000]);
            }
            catch (OutOfMemoryException)
            {
                isRefused = true;
            }

            try
            {
                GoDown(0);
                isRefused = false;
            }
            catch (InsufficientExecutionStackException)
            {
                // As it should be.
            }

            result.SetResult(isRefused);
        });
        return result.Task.GetAwaiter().GetResult() ? Environment.TickCount64 - start : null;
    }

    /// <summary>
    /// Takes about as much of the stack for each call as real code. Cosmos looks for a handler only behind 4096 calls, and
    /// with less than 64 bytes for each there would be more of them before <c>StackLimitPlug</c> ends it.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int GoDown(int depth)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        Span<byte> used = stackalloc byte[128];
        used[depth & 127] = 1;
        return GoDown(depth + 1) + used[0];
    }

    private static Task<int> CreateObjects(ProcessTable processes)
    {
        // A piece has 8192 bytes. With 56 for each object 16 are left over, too few to be used again.
        const int Pieces = 60;
        const int ObjectsInPiece = 8192 / 56;
        var result = new TaskCompletionSource<int>();
        processes.Start("heap-check", Identity.SystemName, ProcessKind.Service, _ =>
        {
            object[] objects = new object[Pieces * ObjectsInPiece];
            int[] codes = new int[objects.Length];
            for (int i = 0; i < objects.Length; i++)
            {
                objects[i] = new byte[32];
                codes[i] = RuntimeHelpers.GetHashCode(objects[i]);
                if (i % ObjectsInPiece == ObjectsInPiece / 2)
                {
                    Thread.Sleep(1);
                }
            }

            int lost = 0;
            for (int i = 0; i < objects.Length; i++)
            {
                lost += RuntimeHelpers.GetHashCode(objects[i]) == codes[i] ? 0 : 1;
            }

            result.SetResult(lost);
        });
        return result.Task;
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

    [InlineArray(Count)]
    private struct ManyReferences
    {
        public const int Count = 600;

        private object? _first;
    }
}
