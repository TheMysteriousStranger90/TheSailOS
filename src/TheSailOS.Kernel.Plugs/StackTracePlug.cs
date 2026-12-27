using System.Runtime.CompilerServices;
using Cosmos.Build.API.Attributes;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Keeps stack traces short. Cosmos 3.0.105 copies the whole trace again for each call an exception passes, so one from a
/// depth of 3000 calls made hundreds of megabytes of garbage and took half a minute. The nearest calls say enough.
/// </summary>
[Plug("Cosmos.Kernel.Core.Runtime.StackTraceMetadata")]
internal static unsafe class StackTracePlug
{
    private const int MaximumCalls = 40;

    /// <summary>An exception that is thrown again and again on its way gets no more than this.</summary>
    private const int MaximumLength = 4000;

    /// <summary>For so long nothing is asked between two calls of the same exception.</summary>
    private const long PauseMilliseconds = 100;

    // Two threads may disturb each other here. Then a trace is shorter or longer, nothing else.
    private static nuint s_place;
    private static long s_time;
    private static int s_count;

    /// <summary>For what is left out.</summary>
    private static string? s_rest;

    /// <summary>Called for each call on the way of an exception, from the same place on the stack.</summary>
    [PlugMember]
    public static bool TryGetMethodNameFromStartAddress(nuint address, out string name)
    {
        byte here;
        long now = Environment.TickCount64;
        if (s_place != (nuint)(&here) || now - s_time > PauseMilliseconds)
        {
            s_place = (nuint)(&here);
            s_count = 0;
        }

        s_time = now;
        name = "";
        if (++s_count > MaximumCalls)
        {
            return false;
        }

        name = GetMethodNameFromStartAddressIfAvailable(null, address, out bool isHidden) ?? "";
        return name.Length > 0 && !isHidden;
    }

    /// <summary>Gives the place where the next call is added.</summary>
    [PlugMember]
    public static ref string? GetStackTraceString(Exception exception)
    {
        ref string? trace = ref GetTrace(exception);
        if (trace is { Length: > MaximumLength })
        {
            s_rest = null;
            return ref s_rest;
        }

        return ref trace;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_stackTraceString")]
    private static extern ref string? GetTrace(Exception exception);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
    private static extern string? GetMethodNameFromStartAddressIfAvailable(
        [UnsafeAccessorType("Cosmos.Kernel.Core.Runtime.StackTraceMetadata, Cosmos.Kernel.Core")] object? type, nuint address, out bool isHidden);
}
