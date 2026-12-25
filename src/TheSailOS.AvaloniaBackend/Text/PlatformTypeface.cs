using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace TheSailOS.AvaloniaBackend.Text;

/// <summary>A TrueType font file in memory. Avalonia itself reads the tables.</summary>
internal sealed class PlatformTypeface : IPlatformTypeface
{
    private const int DirectoryStart = 12;
    private const int DirectoryEntrySize = 16;

    private readonly byte[] _file;
    private readonly Dictionary<uint, ReadOnlyMemory<byte>> _tables = [];

    public PlatformTypeface(byte[] file, FontSimulations simulations)
    {
        _file = file;
        FontSimulations = simulations;

        if (file.Length < DirectoryStart)
        {
            throw new InvalidDataException("The font file is too short.");
        }

        int count = BinaryPrimitives.ReadUInt16BigEndian(file.AsSpan(4));
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> entry = file.AsSpan(DirectoryStart + (i * DirectoryEntrySize), DirectoryEntrySize);
            uint tag = BinaryPrimitives.ReadUInt32BigEndian(entry);
            int offset = checked((int)BinaryPrimitives.ReadUInt32BigEndian(entry[8..]));
            int length = checked((int)BinaryPrimitives.ReadUInt32BigEndian(entry[12..]));
            _tables[tag] = file.AsMemory(offset, length);
        }
    }

    public string FamilyName => "";

    public FontWeight Weight => FontWeight.Normal;

    public FontStyle Style => FontStyle.Normal;

    public FontStretch Stretch => FontStretch.Normal;

    public FontSimulations FontSimulations { get; }

    public bool TryGetTable(OpenTypeTag tag, out ReadOnlyMemory<byte> table) => _tables.TryGetValue(tag, out table);

    public bool TryGetStream([NotNullWhen(true)] out Stream? stream)
    {
        stream = new MemoryStream(_file, writable: false);
        return true;
    }

    public void Dispose()
    {
    }
}
