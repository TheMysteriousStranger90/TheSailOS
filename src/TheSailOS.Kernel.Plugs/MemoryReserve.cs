using System.Runtime.CompilerServices;

namespace TheSailOS.Kernel.Plugs;

/// <summary>Memory that is kept for small objects, so that an exception can be made and handled when large ones find no place.</summary>
internal static class MemoryReserve
{
    private const ulong PageSize = 4096;
    private const ulong ReservedPages = 6 * 1024 * 1024 / PageSize;

    public static bool IsTouched => CountFreePages(null) < ReservedPages;

    /// <summary>Collects what nobody needs any more before it says no.</summary>
    public static bool HasRoomFor(ulong size)
    {
        if (size > int.MaxValue)
        {
            return false;
        }

        ulong pages = (size / PageSize) + ReservedPages;
        if (CountFreePages(null) < pages)
        {
            GC.Collect();
        }

        return CountFreePages(null) >= pages;
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "get_FreePageCount")]
    private static extern ulong CountFreePages([UnsafeAccessorType("Cosmos.Kernel.Core.Memory.PageAllocator, Cosmos.Kernel.Core")] object? type);
}
