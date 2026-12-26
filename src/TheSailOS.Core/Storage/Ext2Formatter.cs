using System.Buffers.Binary;
using System.Text;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Makes an empty ext2 volume. That of Cosmos 3.0.105 does not say that the copies of the superblock are missing, so Linux
/// takes the volume for damaged and would "repair" it. This one is checked with e2fsck.
/// </summary>
public static class Ext2Formatter
{
    private const int BlockSize = 4096;

    /// <summary>One block of the bitmap has a bit for each of them.</summary>
    private const uint BlocksPerGroup = 8 * BlockSize;

    /// <summary>A file for each 32 KB is more than a stick needs.</summary>
    private const uint InodesPerGroup = 4096;
    private const int InodeSize = 128;
    private const uint InodeTableBlocks = InodesPerGroup * InodeSize / BlockSize;
    private const int DescriptorSize = 32;
    private const int SuperblockPlace = 1024;

    private const uint RootInode = 2;

    /// <summary>The first one that is not reserved. The directory for what e2fsck finds gets it.</summary>
    private const uint FoundInode = 11;

    /// <summary>A last group with fewer blocks is not worth its tables.</summary>
    private const uint SmallestGroup = InodeTableBlocks + 64;
    private const int LongestLabel = 16;

    /// <param name="size">The size of the volume in bytes.</param>
    /// <param name="label">Its name, or an empty text.</param>
    /// <param name="now">The time of the first files.</param>
    /// <param name="write">Writes blocks of 4096 bytes at a place in bytes.</param>
    /// <exception cref="ArgumentException">The volume is too small or too large.</exception>
    public static void Format(ulong size, string label, DateTimeOffset now, Action<ulong, byte[]> write)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(write);

        ulong available = size / BlockSize;
        if (available < 2 * SmallestGroup || available > uint.MaxValue)
        {
            throw new ArgumentException("ext2 needs between 2 MiB and 16 TiB.");
        }

        uint blocks = (uint)available;
        if (blocks % BlocksPerGroup is > 0 and < SmallestGroup && blocks > BlocksPerGroup)
        {
            blocks -= blocks % BlocksPerGroup;
        }

        uint groups = ((blocks - 1) / BlocksPerGroup) + 1;
        uint descriptorBlocks = (uint)(((ulong)groups * DescriptorSize + BlockSize - 1) / BlockSize);
        var descriptors = new byte[descriptorBlocks * BlockSize];
        uint free = 0;

        // The two directories are behind the tables of the first group.
        uint firstData = 0;
        for (uint group = 0; group < groups; group++)
        {
            uint start = group * BlocksPerGroup;
            uint length = Math.Min(BlocksPerGroup, blocks - start);
            uint blockBitmap = start + (HasCopy(group) ? 1 + descriptorBlocks : 0);
            uint table = blockBitmap + 2;
            uint used = table + InodeTableBlocks - start;
            uint directories = 0;
            if (group == 0)
            {
                firstData = used;
                used += 2;
                directories = 2;
            }

            Span<byte> descriptor = descriptors.AsSpan((int)group * DescriptorSize, DescriptorSize);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor, blockBitmap);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor[4..], blockBitmap + 1);
            BinaryPrimitives.WriteUInt32LittleEndian(descriptor[8..], table);
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor[12..], (ushort)(length - used));
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor[14..], (ushort)(InodesPerGroup - (group == 0 ? FoundInode : 0)));
            BinaryPrimitives.WriteUInt16LittleEndian(descriptor[16..], (ushort)directories);
            free += length - used;

            // What is behind the end of the group counts as used too.
            byte[] bitmap = new byte[BlockSize];
            Mark(bitmap, 0, used);
            Mark(bitmap, length, BlocksPerGroup);
            write(Place(blockBitmap), bitmap);
            byte[] inodes = new byte[BlockSize];
            Mark(inodes, 0, group == 0 ? FoundInode : 0);
            Mark(inodes, InodesPerGroup, BlocksPerGroup);
            write(Place(blockBitmap + 1), inodes);
            byte[] empty = new byte[InodeTableBlocks * BlockSize];
            if (group == 0)
            {
                WriteDirectoryInode(empty, RootInode, mode: 0x41ED, links: 3, firstData, now);
                WriteDirectoryInode(empty, FoundInode, mode: 0x41C0, links: 2, firstData + 1, now);
            }

            write(Place(table), empty);
        }

        write(Place(firstData), CreateDirectory(RootInode, RootInode, (FoundInode, "lost+found")));
        write(Place(firstData + 1), CreateDirectory(FoundInode, RootInode));

        byte[] id = Guid.NewGuid().ToByteArray();
        for (uint group = 0; group < groups; group++)
        {
            if (HasCopy(group))
            {
                byte[] superblock = CreateSuperblock(blocks, groups, free, group, label, id, now);
                byte[] first = new byte[BlockSize];
                superblock.CopyTo(first, group == 0 ? SuperblockPlace : 0);
                write(Place((group * BlocksPerGroup) + 1), descriptors);

                // The first one comes last: until then there is no volume.
                if (group > 0)
                {
                    write(Place(group * BlocksPerGroup), first);
                }
            }
        }

        byte[] beginning = new byte[BlockSize];
        CreateSuperblock(blocks, groups, free, 0, label, id, now).CopyTo(beginning, SuperblockPlace);
        write(0, beginning);
    }

    /// <summary>Copies of the superblock are in the groups 0 and 1 and the powers of 3, 5 and 7.</summary>
    internal static bool HasCopy(uint group)
    {
        if (group <= 1)
        {
            return true;
        }

        foreach (uint factor in (ReadOnlySpan<uint>)[3, 5, 7])
        {
            uint power = factor;
            while (power < group)
            {
                power *= factor;
            }

            if (power == group)
            {
                return true;
            }
        }

        return false;
    }

    private static ulong Place(uint block) => (ulong)block * BlockSize;

    private static void Mark(byte[] bitmap, uint from, uint to)
    {
        for (uint bit = from; bit < to; bit++)
        {
            bitmap[bit / 8] |= (byte)(1 << (int)(bit % 8));
        }
    }

    private static byte[] CreateSuperblock(uint blocks, uint groups, uint free, uint group, string label, byte[] id, DateTimeOffset now)
    {
        byte[] block = new byte[1024];
        uint time = (uint)now.ToUnixTimeSeconds();
        Write(0, groups * InodesPerGroup);
        Write(4, blocks);
        Write(12, free);
        Write(16, (groups * InodesPerGroup) - FoundInode);
        Write(24, 2); // blocks of 1024 << 2
        Write(28, 2);
        Write(32, BlocksPerGroup);
        Write(36, BlocksPerGroup);
        Write(40, InodesPerGroup);
        Write(48, time);
        WriteShort(54, ushort.MaxValue); // never checked by itself
        WriteShort(56, 0xEF53);
        WriteShort(58, 1); // clean
        WriteShort(60, 1); // goes on after an error
        Write(64, time);
        Write(76, 1); // with the fields below
        Write(84, FoundInode);
        WriteShort(88, InodeSize);
        WriteShort(90, (ushort)group);
        Write(96, 0x2); // directories know the types of files
        Write(100, 0x1); // copies of the superblock in some groups only
        id.CopyTo(block, 104);
        byte[] name = Encoding.ASCII.GetBytes(label);
        name.AsSpan(0, Math.Min(name.Length, LongestLabel)).CopyTo(block.AsSpan(120));
        return block;

        void Write(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(offset), value);

        void WriteShort(int offset, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(offset), value);
    }

    private static void WriteDirectoryInode(byte[] table, uint number, ushort mode, ushort links, uint block, DateTimeOffset now)
    {
        const int SectorsPerBlock = BlockSize / 512;

        Span<byte> inode = table.AsSpan((int)(number - 1) * InodeSize, InodeSize);
        uint time = (uint)now.ToUnixTimeSeconds();
        BinaryPrimitives.WriteUInt16LittleEndian(inode, mode);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[4..], BlockSize);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[8..], time);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[12..], time);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[16..], time);
        BinaryPrimitives.WriteUInt16LittleEndian(inode[26..], links);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[28..], SectorsPerBlock);
        BinaryPrimitives.WriteUInt32LittleEndian(inode[40..], block);
    }

    /// <summary>A directory with itself, its parent and what else is in it. The last entry reaches to the end of the block.</summary>
    private static byte[] CreateDirectory(uint self, uint parent, params ReadOnlySpan<(uint Inode, string Name)> others)
    {
        const byte DirectoryType = 2;
        const int EntryHeader = 8;

        byte[] block = new byte[BlockSize];
        (uint Inode, string Name)[] entries = [(self, "."), (parent, ".."), .. others];
        int place = 0;
        foreach ((int number, (uint inode, string name)) in entries.Index())
        {
            int length = number == entries.Length - 1 ? BlockSize - place : (EntryHeader + name.Length + 3) & ~3;
            BinaryPrimitives.WriteUInt32LittleEndian(block.AsSpan(place), inode);
            BinaryPrimitives.WriteUInt16LittleEndian(block.AsSpan(place + 4), (ushort)length);
            block[place + 6] = (byte)name.Length;
            block[place + 7] = DirectoryType;
            Encoding.ASCII.GetBytes(name).CopyTo(block, place + EntryHeader);
            place += length;
        }

        return block;
    }
}
