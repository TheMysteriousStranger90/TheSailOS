using System.Buffers.Binary;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Storage;

/// <summary>Whether Linux is content was tried out with e2fsck. This looks after what would go wrong first.</summary>
public sealed class Ext2FormatterTests
{
    private const ulong Mebibyte = 1024 * 1024;

    [Theory]
    [InlineData(8)]
    [InlineData(129)]
    [InlineData(400)]
    [InlineData(1300)]
    public void Format_AnySize_CountsAddUp(int mebibytes)
    {
        ulong size = (ulong)mebibytes * Mebibyte;
        var blocks = new Dictionary<ulong, byte[]>();
        Ext2Formatter.Format(size, "Penguin", DateTimeOffset.UnixEpoch.AddYears(50), (place, bytes) =>
        {
            Assert.True(place + (ulong)bytes.Length <= size);
            for (int at = 0; at < bytes.Length; at += 4096)
            {
                blocks[(place / 4096) + (ulong)(at / 4096)] = bytes[at..(at + 4096)];
            }
        });

        byte[] superblock = blocks[0][1024..2048];
        uint count = Read(superblock, 4);
        uint groups = ((count - 1) / 32768) + 1;
        uint free = 0;
        for (uint group = 0; group < groups; group++)
        {
            byte[] descriptor = blocks[1 + (group / 128)].AsSpan((int)(group % 128) * 32, 32).ToArray();
            byte[] bitmap = blocks[Read(descriptor, 0)];
            uint length = Math.Min(32768, count - (group * 32768));
            uint unused = (uint)Enumerable.Range(0, 32768).Count(bit => (bitmap[bit / 8] & (1 << (bit % 8))) == 0);
            Assert.Equal(unused, BinaryPrimitives.ReadUInt16LittleEndian(descriptor.AsSpan(12)));
            Assert.True(unused < length);
            free += unused;

            // Everything that was written is marked as used, and nothing lies on something else.
            foreach (ulong written in blocks.Keys.Where(block => block / 32768 == group))
            {
                int bit = (int)(written % 32768);
                Assert.NotEqual(0, bitmap[bit / 8] & (1 << (bit % 8)));
            }

            if (Ext2Formatter.HasCopy(group) && group > 0)
            {
                Assert.Equal(0xEF53, BinaryPrimitives.ReadUInt16LittleEndian(blocks[group * 32768].AsSpan(56)));
                Assert.Equal(blocks[1], blocks[(group * 32768) + 1]);
            }
        }

        Assert.Equal(free, Read(superblock, 12));
        Assert.Equal((MediaFormat.Ext2, "Penguin"), VolumeLabel.Read(4096, (sector, length) => [.. Enumerable.Range(0, length).SelectMany(i => blocks[sector + (ulong)i])]));
    }

    [Fact]
    public void HasCopy_PowersOnly()
    {
        Assert.Equal([0u, 1, 3, 5, 7, 9, 25, 27, 49, 81], Enumerable.Range(0, 100).Select(static group => (uint)group).Where(Ext2Formatter.HasCopy));
    }

    private static uint Read(byte[] bytes, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
}
