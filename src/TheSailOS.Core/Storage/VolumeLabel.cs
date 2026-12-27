using System.Buffers.Binary;
using System.Text;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Looks at the first sectors of a volume: which format it has and what its owner has called it. What stands there
/// comes from strangers, so every number is checked.
/// </summary>
public static class VolumeLabel
{
    private const int IsoSector = 2048;
    private const int IsoDescriptor = 16;
    private const int EntrySize = 32;
    private const int LabelAttribute = 0x08;
    private const int LongNameAttributes = 0x0F;

    /// <summary>The label is one of the first entries of the root directory.</summary>
    private const int SectorsToSearch = 8;

    /// <param name="sectorSize">In bytes.</param>
    /// <param name="read">Reads so many sectors from a place on.</param>
    /// <returns>The format, and the label or an empty text.</returns>
    public static (MediaFormat Format, string Label) Read(int sectorSize, Func<ulong, int, byte[]> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        return sectorSize == IsoSector && ReadIso(read) is { } iso ? iso : ReadFat(sectorSize, read) ?? ReadExt(sectorSize, read) ?? (MediaFormat.Unknown, "");
    }

    /// <summary>Makes a name for a directory out of a label.</summary>
    public static string ToName(string label, MediaKind kind)
    {
        ArgumentNullException.ThrowIfNull(label);

        string name = string.Concat(label.Where(static character => !char.IsControl(character) && character != '\uFFFD' && !"\\/:*?\"<>|".Contains(character, StringComparison.Ordinal)))
            .Trim().TrimEnd('.', ' ');
        return name.Length > 0 && name != "NO NAME" ? name : kind == MediaKind.Disc ? "CD" : "USB";
    }

    /// <summary>Makes a label of what a user has typed. FAT has room for eleven capital letters.</summary>
    public static string ToLabel(string name, MediaFormat format)
    {
        ArgumentNullException.ThrowIfNull(name);

        bool isFat = format == MediaFormat.Fat;
        string label = string.Concat(name.Where(static character => char.IsAsciiLetterOrDigit(character) || character is ' ' or '-' or '_')).Trim();
        label = label[..Math.Min(label.Length, isFat ? 11 : 16)].TrimEnd();
        return isFat ? label.ToUpperInvariant() : label;
    }

    private static (MediaFormat, string)? ReadIso(Func<ulong, int, byte[]> read)
    {
        byte[] descriptor = read(IsoDescriptor, 1);
        return descriptor.AsSpan(1, 5).SequenceEqual("CD001"u8) ? (MediaFormat.Iso9660, Decode(descriptor.AsSpan(40, 32))) : null;
    }

    private static (MediaFormat, string)? ReadFat(int sectorSize, Func<ulong, int, byte[]> read)
    {
        byte[] boot = read(0, 1);
        int sectorsPerCluster = boot[13];
        int reserved = BinaryPrimitives.ReadUInt16LittleEndian(boot.AsSpan(14));
        int copies = boot[16];
        int rootEntries = BinaryPrimitives.ReadUInt16LittleEndian(boot.AsSpan(17));
        uint sectorsPerTable = BinaryPrimitives.ReadUInt16LittleEndian(boot.AsSpan(22));

        // NTFS and exFAT have the same mark at the end, but zeros where FAT has these numbers.
        if (boot[510] != 0x55 || boot[511] != 0xAA
            || BinaryPrimitives.ReadUInt16LittleEndian(boot.AsSpan(11)) != sectorSize
            || !int.IsPow2(sectorsPerCluster) || reserved == 0 || copies is 0 or > 4)
        {
            return null;
        }

        bool isFat32 = sectorsPerTable == 0;
        ulong root;
        if (isFat32)
        {
            sectorsPerTable = BinaryPrimitives.ReadUInt32LittleEndian(boot.AsSpan(36));
            uint cluster = BinaryPrimitives.ReadUInt32LittleEndian(boot.AsSpan(44));
            if (sectorsPerTable == 0 || cluster < 2)
            {
                return null;
            }

            root = (ulong)reserved + ((ulong)copies * sectorsPerTable) + ((ulong)(cluster - 2) * (ulong)sectorsPerCluster);
        }
        else
        {
            root = (ulong)reserved + ((ulong)copies * sectorsPerTable);
        }

        // Windows writes a new label only into the directory, so that one counts.
        int sectors = Math.Min(SectorsToSearch, isFat32 ? sectorsPerCluster : ((rootEntries * EntrySize) + sectorSize - 1) / sectorSize);
        string label = sectors > 0 ? FindLabel(read(root, sectors)) : "";
        return (MediaFormat.Fat, label.Length > 0 ? label : Decode(boot.AsSpan(isFat32 ? 71 : 43, 11)));
    }

    /// <summary>
    /// ext2, ext3 and ext4 have the same mark. What a volume uses beyond ext2 is in three sets of flags, and Cosmos looks at
    /// none of them: it would open an ext4 volume and damage it.
    /// </summary>
    private static (MediaFormat, string)? ReadExt(int sectorSize, Func<ulong, int, byte[]> read)
    {
        const int SuperblockPlace = 1024;
        const int SuperblockSize = 1024;
        const ushort Mark = 0xEF53;
        const ushort Clean = 1;

        // Names in directories have a type. Everything else changes how files are found.
        const uint KnownIncompatible = 0x2;

        // Fewer copies of the superblock, and files of more than 2 GB.
        const uint KnownForWriting = 0x1 | 0x2;

        // The journal of ext3 and the index of directories, which has to be kept up to date.
        const uint Harmful = 0x4 | 0x20;

        int first = SuperblockPlace / sectorSize;
        byte[] sectors = read((ulong)first, ((SuperblockPlace + SuperblockSize) / sectorSize) - first + (SuperblockPlace % sectorSize == 0 ? 0 : 1));
        ReadOnlySpan<byte> block = sectors.AsSpan(SuperblockPlace - (first * sectorSize), Math.Min(SuperblockSize, sectors.Length - (SuperblockPlace - (first * sectorSize))));
        if (BinaryPrimitives.ReadUInt16LittleEndian(block[56..]) != Mark)
        {
            return null;
        }

        string label = Decode(block.Slice(120, 16));
        uint compatible = BinaryPrimitives.ReadUInt32LittleEndian(block[92..]);
        uint incompatible = BinaryPrimitives.ReadUInt32LittleEndian(block[96..]);
        uint forWriting = BinaryPrimitives.ReadUInt32LittleEndian(block[100..]);
        if ((incompatible & ~KnownIncompatible) != 0)
        {
            // ext4, or an ext3 whose journal still holds what has to be written.
            return (MediaFormat.Unknown, label);
        }

        bool isSafe = (compatible & Harmful) == 0 && (forWriting & ~KnownForWriting) == 0 && BinaryPrimitives.ReadUInt16LittleEndian(block[58..]) == Clean;
        return (isSafe ? MediaFormat.Ext2 : MediaFormat.Ext2ReadOnly, label);
    }

    private static string FindLabel(ReadOnlySpan<byte> directory)
    {
        for (int at = 0; at + EntrySize <= directory.Length && directory[at] != 0; at += EntrySize)
        {
            int attributes = directory[at + 11];
            if (directory[at] != 0xE5 && (attributes & LongNameAttributes) != LongNameAttributes && (attributes & LabelAttribute) != 0)
            {
                return Decode(directory.Slice(at, 11));
            }
        }

        return "";
    }

    private static string Decode(ReadOnlySpan<byte> text) => Encoding.ASCII.GetString(text).TrimEnd(' ', '\0').Replace('?', '_');
}
