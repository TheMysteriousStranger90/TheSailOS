using Cosmos.Kernel.HAL.Devices.Storage;

namespace TheSailOS.Kernel.Storage;

/// <summary>A disk in memory for the live system.</summary>
internal sealed class MemoryBlockDevice(string name, int blockCount) : IBlockDevice
{
    private const int SectorSize = 512;
    private readonly byte[] _storage = new byte[blockCount * SectorSize];

    public string Name => name;

    public ulong BlockSize => SectorSize;

    public ulong BlockCount => (ulong)blockCount;

    public void ReadBlock(ulong blockNo, ulong blockCount, Span<byte> data) => Slice(blockNo, blockCount).CopyTo(data);

    public void WriteBlock(ulong blockNo, ulong blockCount, ReadOnlySpan<byte> data) =>
        data[..checked((int)blockCount * SectorSize)].CopyTo(Slice(blockNo, blockCount));

    public void Flush()
    {
    }

    private Span<byte> Slice(ulong blockNo, ulong count) =>
        _storage.AsSpan(checked((int)blockNo * SectorSize), checked((int)count * SectorSize));
}
