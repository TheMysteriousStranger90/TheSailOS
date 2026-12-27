using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Storage;

public sealed class SparseMemoryTests
{
    private const int Piece = 64 * 1024;

    private readonly SparseMemory _memory = new(1024 * 1024);

    [Fact]
    public void Write_AcrossPieces_IsReadBack()
    {
        byte[] data = [.. Enumerable.Range(0, 3 * Piece).Select(i => (byte)(i % 251))];

        _memory.Write(Piece - 100, data);

        byte[] read = new byte[data.Length + 200];
        _memory.Read(Piece - 200, read);
        Assert.Equal(new byte[100], read[..100]);
        Assert.Equal(data, read[100..^100]);
        Assert.Equal(new byte[100], read[^100..]);
        Assert.Equal(4 * Piece, _memory.UsedMemory);
    }

    [Fact]
    public void Write_Zeros_TakesNoMemoryButErases()
    {
        _memory.Write(0, new byte[1024 * 1024]);
        Assert.Equal(0, _memory.UsedMemory);

        _memory.Write(10, [1, 2, 3]);
        _memory.Write(11, [0]);

        byte[] read = new byte[3];
        _memory.Read(10, read);
        Assert.Equal([1, 0, 3], read);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData((1024 * 1024) - 9)]
    [InlineData(long.MaxValue)]
    public void ReadAndWrite_OutsideOfTheDisk_Fail(long position)
    {
        Assert.Throws<IOException>(() => _memory.Read(position, new byte[10]));
        Assert.Throws<IOException>(() => _memory.Write(position, new byte[10]));
    }
}
