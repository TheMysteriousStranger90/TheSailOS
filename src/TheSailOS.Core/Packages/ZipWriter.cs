using System.Buffers.Binary;
using System.Text;

namespace TheSailOS.Core.Packages;

/// <summary>Writes a ZIP file without packing anything: the kernel can only unpack. Every system can open it.</summary>
internal static class ZipWriter
{
    private const uint EntryMark = 0x04034B50;
    private const uint ListMark = 0x02014B50;
    private const uint EndMark = 0x06054B50;
    private const ushort Version = 20;

    /// <summary>The names are UTF-8.</summary>
    private const ushort Flags = 0x0800;

    /// <summary>The first of January 1980, the oldest day a ZIP file knows: files have no time here.</summary>
    private const ushort Date = 0x21;

    private static readonly uint[] s_table = [.. Enumerable.Range(0, 256).Select(static number =>
    {
        uint value = (uint)number;
        for (int i = 0; i < 8; i++)
        {
            value = (value & 1) != 0 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
        }

        return value;
    })];

    public static byte[] Write(IEnumerable<KeyValuePair<string, byte[]>> files)
    {
        using var stream = new MemoryStream();
        using var list = new MemoryStream();
        int count = 0;
        foreach ((string path, byte[] contents) in files)
        {
            byte[] name = Encoding.UTF8.GetBytes(path);
            uint checksum = GetChecksum(contents);
            uint place = (uint)stream.Position;
            Put(stream, EntryMark);
            PutHead(stream, checksum, contents.Length, name.Length);
            stream.Write(name);
            stream.Write(contents);

            Put(list, ListMark);
            Put(list, Version);
            PutHead(list, checksum, contents.Length, name.Length);

            // No comment, the first disk, no attributes.
            list.Write(new byte[10]);
            Put(list, place);
            list.Write(name);
            count++;
        }

        uint start = (uint)stream.Position;
        stream.Write(list.ToArray());
        Put(stream, EndMark);
        Put(stream, 0u);
        Put(stream, (ushort)count);
        Put(stream, (ushort)count);
        Put(stream, (uint)list.Length);
        Put(stream, start);
        Put(stream, (ushort)0);
        return stream.ToArray();
    }

    internal static uint GetChecksum(ReadOnlySpan<byte> contents)
    {
        uint value = uint.MaxValue;
        foreach (byte each in contents)
        {
            value = s_table[(value ^ each) & 0xFF] ^ (value >> 8);
        }

        return ~value;
    }

    private static void PutHead(Stream stream, uint checksum, int length, int nameLength)
    {
        Put(stream, Version);
        Put(stream, Flags);
        Put(stream, (ushort)0);
        Put(stream, (ushort)0);
        Put(stream, Date);
        Put(stream, checksum);
        Put(stream, (uint)length);
        Put(stream, (uint)length);
        Put(stream, (ushort)nameLength);
        Put(stream, (ushort)0);
    }

    private static void Put(Stream stream, uint value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void Put(Stream stream, ushort value)
    {
        Span<byte> bytes = stackalloc byte[2];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, value);
        stream.Write(bytes);
    }
}
