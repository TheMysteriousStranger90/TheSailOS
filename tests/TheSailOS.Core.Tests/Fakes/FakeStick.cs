using System.Buffers.Binary;
using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Fakes;

/// <summary>A stick or a disc. Its files are a directory of Windows, and its first sectors are made here.</summary>
internal sealed class FakeStick : IDisposable
{
    private const int RootSector = 100;
    private readonly byte[] _sectors;

    public FakeStick(string label, MediaKind kind = MediaKind.Usb, string id = "usb0p0", bool isKnown = true)
    {
        int size = kind == MediaKind.Disc ? 2048 : 512;
        Info = new MediaInfo(id, kind, 64 * 1024 * 1024, size, this);
        _sectors = new byte[size * 128];
        if (isKnown && kind == MediaKind.Disc)
        {
            "\u0001CD001"u8.CopyTo(_sectors.AsSpan(16 * size));
            Encoding.ASCII.GetBytes(label.PadRight(32)).CopyTo(_sectors, (16 * size) + 40);
        }
        else if (isKnown)
        {
            WriteFat32(label);
        }

        Directory = System.IO.Directory.CreateTempSubdirectory("sail-stick-").FullName;
    }

    public MediaInfo Info { get; }

    /// <summary>The disk it is a partition of.</summary>
    public string Disk => Info.Id[..^2];

    public string Directory { get; }

    public bool IsMounted { get; set; }

    /// <summary>Names that are symbolic links, wherever they are. Windows lets only administrators make real ones.</summary>
    public HashSet<string> Links { get; } = [];

    public byte[] Read(ulong sector, int count) => _sectors.AsSpan((int)sector * Info.SectorSize, count * Info.SectorSize).ToArray();

    public void Dispose()
    {
        if (System.IO.Directory.Exists(Directory))
        {
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }

    private void WriteFat32(string label)
    {
        Span<byte> boot = _sectors.AsSpan(0, 512);
        BinaryPrimitives.WriteUInt16LittleEndian(boot[11..], 512);
        boot[13] = 8;
        BinaryPrimitives.WriteUInt16LittleEndian(boot[14..], 32);
        boot[16] = 2;
        BinaryPrimitives.WriteUInt32LittleEndian(boot[36..], (RootSector - 32) / 2);
        BinaryPrimitives.WriteUInt32LittleEndian(boot[44..], 2);
        "NO NAME    "u8.CopyTo(boot[71..]);
        (boot[510], boot[511]) = (0x55, 0xAA);

        // First a deleted entry and a part of a long name, as they happen to be there.
        Span<byte> root = _sectors.AsSpan(RootSector * 512, 512);
        (root[0], root[11]) = (0xE5, 0x08);
        (root[32], root[32 + 11]) = (0x41, 0x0F);
        if (label.Length > 0)
        {
            Encoding.ASCII.GetBytes(label.PadRight(11)).CopyTo(root[64..]);
            root[64 + 11] = 0x08;
        }
    }
}
