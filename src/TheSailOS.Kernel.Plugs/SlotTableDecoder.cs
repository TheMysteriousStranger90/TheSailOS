using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics.Arm;
using Cosmos.Kernel.Core.Memory.GarbageCollector.GcInfo;

namespace TheSailOS.Kernel.Plugs;

/// <summary>
/// Reads the list of places in which a method may keep references: registers, then the stack, then those places on the
/// stack that always count. The format is the one of .NET, <c>GcSlotDecoder::DecodeSlotTable</c> in <c>gcinfodecoder.cpp</c>.
/// It runs during a collection, so it must not allocate.
/// </summary>
internal static unsafe class SlotTableDecoder
{
    /// <summary>The largest view has 1300.</summary>
    private const int LargeCapacity = 8192;
    private const int DescriptionSize = 20;

    // Sizes of the pieces of numbers, from gcinfotypes.h.
    private const int StackCountSize = 2;
    private const int UntrackedCountSize = 1;
    private const int RegisterSize = 3;
    private const int RegisterStepSize = 2;
    private const int OffsetSize = 6;
    private const int OffsetStepSize = 4;

    /// <summary>Offsets count in references.</summary>
    private const int OffsetShift = 3;

#pragma warning disable CS0649 // It is written through its address.
    private static LargeTable s_large;
#pragma warning restore CS0649

    /// <summary>The only size that depends on the processor.</summary>
    private static int RegisterCountSize => ArmBase.Arm64.IsSupported ? 3 : 2;

    public static void Decode(ref GcSlotTable table, ref GcInfoBitStreamReader reader, GcSlotDesc* buffer, uint capacity)
    {
        uint registers = reader.ReadFlag() ? reader.ReadUnsigned(RegisterCountSize) : 0;
        uint stack = 0;
        uint untracked = 0;
        if (reader.ReadFlag())
        {
            stack = reader.ReadUnsigned(StackCountSize);
            untracked = reader.ReadUnsigned(UntrackedCountSize);
        }

        uint count = registers + stack + untracked;
        if (count > capacity)
        {
            // Only one table is in use at a time, because everything else stands still.
            buffer = (GcSlotDesc*)Unsafe.AsPointer(ref s_large);
            capacity = LargeCapacity;
        }

        table.Slots = buffer;
        table.Capacity = capacity;
        table.RegisterCount = registers;
        table.UntrackedCount = untracked;
        table.SlotCount = count;

        // Even then the collector knows what to do.
        table.IsOverflowed = count > capacity;
        ReadRegisters(ref reader, buffer, registers, capacity);
        ReadStack(ref reader, buffer, registers, stack, capacity);
        ReadStack(ref reader, buffer, registers + stack, untracked, capacity);
    }

    private static void ReadRegisters(ref GcInfoBitStreamReader reader, GcSlotDesc* slots, uint count, uint capacity)
    {
        uint register = 0;
        int flags = 0;
        for (uint i = 0; i < count; i++)
        {
            if (i == 0 || flags != 0)
            {
                register = reader.ReadUnsigned(RegisterSize);
                flags = (int)reader.Read(2);
            }
            else
            {
                register += reader.ReadUnsigned(RegisterStepSize) + 1;
            }

            if (i < capacity)
            {
                slots[i] = new GcSlotDesc { IsRegister = true, RegisterNumber = register, Flags = flags };
            }
        }
    }

    private static void ReadStack(ref GcInfoBitStreamReader reader, GcSlotDesc* slots, uint first, uint count, uint capacity)
    {
        int offset = 0;
        int flags = 0;
        for (uint i = first; i < first + count; i++)
        {
            int stackBase = (int)reader.Read(2);
            if (i == first || flags != 0)
            {
                offset = reader.ReadSigned(OffsetSize);
                flags = (int)reader.Read(2);
            }
            else
            {
                offset += (int)reader.ReadUnsigned(OffsetStepSize);
            }

            if (i < capacity)
            {
                slots[i] = new GcSlotDesc { SpOffset = offset << OffsetShift, StackBase = stackBase, Flags = flags };
            }
        }
    }

    [InlineArray(LargeCapacity * DescriptionSize / sizeof(uint))]
    private struct LargeTable
    {
        private uint _first;
    }
}
