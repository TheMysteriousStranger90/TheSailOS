using Cosmos.Kernel.HAL.Devices.Storage;
using TheSailOS.Core.Storage;

namespace TheSailOS.Kernel.Storage;

/// <summary>A disk in memory for the live system.</summary>
internal sealed class MemoryBlockDevice(string name, int blockCount) : IBlockDevice
{
    private const int SectorSize = 512;
    private readonly SparseMemory _storage = new((long)blockCount * SectorSize);

    public string Name => name;

    public ulong BlockSize => SectorSize;

    public ulong BlockCount => (ulong)blockCount;

    public void ReadBlock(ulong blockNo, ulong blockCount, Span<byte> data) =>
        _storage.Read(checked((long)blockNo * SectorSize), data[..checked((int)blockCount * SectorSize)]);

    public void WriteBlock(ulong blockNo, ulong blockCount, ReadOnlySpan<byte> data) =>
        _storage.Write(checked((long)blockNo * SectorSize), data[..checked((int)blockCount * SectorSize)]);

    public void Flush()
    {
    }
}
