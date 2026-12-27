using System.Runtime.CompilerServices;
using Cosmos.Build.API.Attributes;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Says earlier that a stack is nearly full. Parsers and interpreters ask for that and throw an exception. Cosmos 3.0.105
/// looks for its handler among the last 4096 calls only and stops the kernel if it is farther away; .NET would let the
/// calls go on until 128 KiB are left, which may be twice as many.
/// </summary>
[Plug("System.Runtime.CompilerServices.RuntimeHelpers")]
internal static unsafe class StackLimitPlug
{
    [PlugMember]
    private static byte* GetSufficientStackLimit()
    {
        RhGetCurrentThreadStackBounds(null, out IntPtr lower, out IntPtr upper);
        byte* top = (byte*)upper;
        return top - ((top - (byte*)lower) / 4);
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod)]
    private static extern void RhGetCurrentThreadStackBounds(
        [UnsafeAccessorType("System.Runtime.RuntimeImports, System.Private.CoreLib")] object? type, out IntPtr lower, out IntPtr upper);
}
