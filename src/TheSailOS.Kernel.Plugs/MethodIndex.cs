using System.Runtime.InteropServices;
using static Cosmos.Kernel.Core.Runtime.GcInfo.MethodGcInfoLookup;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Finds what the kernel file says about a method (the section <c>.eh_frame</c>) by the address of an instruction in it.
/// Cosmos 3.0.105 reads that section from its beginning each time, past a hundred thousand methods: for each call on the
/// way of an exception, and for each call on each stack while the garbage collector lets everything stand still.
/// </summary>
public static unsafe partial class MethodIndex
{
    /// <summary>The beginning of each method, counted from <see cref="s_base"/>, in ascending order.</summary>
    private static uint[]? s_begins;

    /// <summary>Where its record is, counted from the beginning of the section.</summary>
    private static uint[]? s_records;
    private static byte* s_section;
    private static nuint s_base;
    private static volatile bool s_isReady;

    /// <summary>How many methods are in the index.</summary>
    public static int Count => s_isReady ? s_begins!.Length : 0;

    /// <summary>Reads the section once. Until then the slow way is used.</summary>
    public static void Build()
    {
        byte* start = GetStart();
        byte* end = GetEnd();
        int count = 0;
        nuint lowest = nuint.MaxValue;
        for (byte* record = start; Next(ref record, end, out _, out nuint begin, out _);)
        {
            count++;
            lowest = Math.Min(lowest, begin);
        }

        uint[] begins = new uint[count];
        uint[] records = new uint[count];
        int i = 0;
        for (byte* record = start; i < count && Next(ref record, end, out byte* found, out nuint begin, out _); i++)
        {
            begins[i] = (uint)(begin - lowest);
            records[i] = (uint)(found - start);
        }

        Array.Sort(begins, records);
        s_section = start;
        s_base = lowest;
        s_begins = begins;
        s_records = records;
        s_isReady = count > 0;
    }

    /// <summary>Runs in the collector and while an exception is on its way: nothing here may make an object.</summary>
    internal static bool TryFind(nuint instruction, out MethodCFIInfo info)
    {
        byte* end = GetEnd();
        if (!s_isReady)
        {
            for (byte* record = GetStart(); Next(ref record, end, out byte* found, out nuint begin, out uint length);)
            {
                if (instruction >= begin && instruction < begin + length)
                {
                    info = Read(found);
                    return true;
                }
            }

            info = default;
            return false;
        }

        info = default;
        if (instruction < s_base || instruction - s_base > uint.MaxValue)
        {
            return false;
        }

        uint wanted = (uint)(instruction - s_base);
        uint[] begins = s_begins!;
        int low = 0;
        int high = begins.Length - 1;
        while (low < high)
        {
            int middle = (low + high + 1) >>> 1;
            if (begins[middle] <= wanted)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        // Methods without a length may begin at the same place.
        for (int i = low; i >= 0 && begins[i] == begins[low]; i--)
        {
            byte* record = s_section + s_records![i];
            byte* found = record;
            if (Next(ref record, end, out _, out nuint begin, out uint length) && instruction >= begin && instruction < begin + length)
            {
                info = Read(found);
                return true;
            }
        }

        return false;
    }

    /// <summary>Goes to the next record of a method. Those that many methods share are left out.</summary>
    private static bool Next(ref byte* record, byte* end, out byte* found, out nuint begin, out uint length)
    {
        while (record < end)
        {
            uint size = *(uint*)record;
            if (size is 0 or uint.MaxValue)
            {
                break;
            }

            found = record;
            record += sizeof(uint) + size;
            if (*(uint*)(found + 4) != 0)
            {
                begin = (nuint)(found + 8 + *(int*)(found + 8));
                length = *(uint*)(found + 12);
                return true;
            }
        }

        found = null;
        begin = 0;
        length = 0;
        return false;
    }

    private static MethodCFIInfo Read(byte* record)
    {
        byte* place = record + 8;
        var info = new MethodCFIInfo { MethodStart = (nuint)(place + *(int*)place), pCIE = record + 4 - *(uint*)(record + 4) };
        info.MethodEnd = info.MethodStart + *(uint*)(place + 4);
        place += 8;
        uint extra = 0;
        int shift = 0;
        byte part;
        do
        {
            part = *place++;
            extra |= (uint)(part & 0x7F) << shift;
            shift += 7;
        }
        while ((part & 0x80) != 0);

        if (extra > 0)
        {
            int way = *(int*)place;
            info.pLSDA = way == 0 ? null : place + way;
            place += extra;
        }

        info.pFDEInstrs = place;
        info.pFDEInstrsEnd = record + sizeof(uint) + *(uint*)record;
        return info;
    }

    [LibraryImport("*", EntryPoint = "get_eh_frame_start")]
    [SuppressGCTransition]
    private static partial byte* GetStart();

    [LibraryImport("*", EntryPoint = "get_eh_frame_end")]
    [SuppressGCTransition]
    private static partial byte* GetEnd();
}
