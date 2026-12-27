using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using TheSailOS.Core.Packages;

namespace TheSailOS.Core.Storage;

/// <summary>
/// Reads ZIP, TAR and GZ files. They come from strangers: names that lead out of the archive end everything, links are left
/// out, and names that are not allowed here are changed.
/// </summary>
public static class ArchiveReader
{
    /// <summary>More are no archive but an attempt to fill the disk or the memory.</summary>
    private const int MaximumEntries = 50_000;
    private const int MaximumDepth = 40;

    /// <summary>In the attributes of a ZIP file from Unix the type of a file is in these bits.</summary>
    private const int UnixTypeMask = 0xF000;
    private const int UnixLink = 0xA000;

    /// <summary>Whether this could be an archive, by its name.</summary>
    public static bool IsArchive(string name) => GetKind(name) != Kind.None;

    /// <summary>What the directory for its contents is called.</summary>
    public static string GetTitle(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        string title = name;
        foreach (string ending in (string[])[".tar.gz", ".tgz", ".tar", ".zip", PackageManager.FileEnding, ".gz"])
        {
            if (name.Length > ending.Length && name.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
            {
                title = name[..^ending.Length];
                break;
            }
        }

        return CleanName(title);
    }

    /// <summary>Goes through an archive in the order of its contents.</summary>
    /// <param name="file">The archive.</param>
    /// <param name="visit">Gets each file and directory, and the contents of files or <see langword="null"/>.</param>
    /// <param name="onPiece">Called while something is read that nobody wants to see. It may throw to end it.</param>
    /// <returns>How many links and other things were left out.</returns>
    /// <exception cref="InvalidDataException">It is damaged, or a name leads out of it.</exception>
    public static int Read(FileReader file, Action<ArchiveEntry, Stream?> visit, Action? onPiece = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(visit);

        using var stream = new FileReaderStream(file);
        try
        {
            switch (GetKind(file.Path.Name))
            {
                case Kind.Zip:
                    return ReadZip(stream, visit);
                case Kind.Tar:
                    return ReadTar(stream, visit);
                case Kind.PackedTar:
                    return ReadPacked(stream, unpacked => ReadTar(unpacked, visit), onPiece);

                case Kind.Gz:
                    return ReadPacked(stream, unpacked =>
                    {
                        visit(new ArchiveEntry([GetTitle(file.Path.Name)], IsDirectory: false, Size: -1), unpacked);
                        return 0;
                    }, onPiece);

                default:
                    throw new InvalidDataException($"{file.Path} is no archive that TheSailOS knows.");
            }
        }
        catch (Exception exception) when (exception is NotSupportedException or EndOfStreamException or ArgumentException or OverflowException or FormatException)
        {
            // What the libraries throw at damaged files, and at passwords and methods they do not know.
            throw new InvalidDataException($"{file.Path} is damaged, or packed in a way that TheSailOS does not know.", exception);
        }
    }

    /// <summary>
    /// .NET says nothing about a GZ file that was cut short. Its last four bytes are the length of the contents, or of the
    /// last part of them if it was put together from several.
    /// </summary>
    private static int ReadPacked(FileReaderStream stream, Func<Stream, int> read, Action? onPiece)
    {
        const int LengthSize = 4;

        using var packed = new GZipStream(stream, CompressionMode.Decompress, leaveOpen: true);
        using var counted = new CountingStream(packed);
        int skipped = read(counted);

        // A list leaves out the contents, and an archive may end before its file does.
        byte[] rest = PieceBuffers.Take();
        try
        {
            while (counted.Read(rest) > 0)
            {
                onPiece?.Invoke();
            }
        }
        finally
        {
            PieceBuffers.GiveBack(rest);
        }

        Span<byte> length = stackalloc byte[LengthSize];
        stream.Position = Math.Max(0, stream.Length - LengthSize);
        return stream.ReadAtLeast(length, LengthSize, throwOnEndOfStream: false) == LengthSize && counted.Count >= BinaryPrimitives.ReadUInt32LittleEndian(length)
            ? skipped
            : throw new InvalidDataException("The file ends too early. It was not downloaded or copied completely.");
    }

    private static int ReadZip(FileReaderStream stream, Action<ArchiveEntry, Stream?> visit)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        if (archive.Entries.Count > MaximumEntries)
        {
            throw new InvalidDataException("The archive has too many files.");
        }

        int skipped = 0;
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (((entry.ExternalAttributes >> 16) & UnixTypeMask) == UnixLink)
            {
                skipped++;
                continue;
            }

            if (entry.IsEncrypted)
            {
                throw new InvalidDataException("The archive has a password. TheSailOS cannot open it.");
            }

            bool isDirectory = entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');
            if (Split(entry.FullName) is not { Count: > 0 } names)
            {
                continue;
            }

            if (isDirectory)
            {
                visit(new ArchiveEntry(names, IsDirectory: true, 0), null);
                continue;
            }

            using Stream contents = entry.Open();
            visit(new ArchiveEntry(names, IsDirectory: false, entry.Length), contents);
        }

        return skipped;
    }

    private static int ReadTar(Stream stream, Action<ArchiveEntry, Stream?> visit)
    {
        using var archive = new TarReader(stream);
        int skipped = 0;
        for (int count = 0; archive.GetNextEntry() is { } entry; count++)
        {
            if (count == MaximumEntries)
            {
                throw new InvalidDataException("The archive has too many files.");
            }

            bool isDirectory = entry.EntryType == TarEntryType.Directory;
            if (!isDirectory && entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile or TarEntryType.ContiguousFile))
            {
                skipped++;
                continue;
            }

            if (Split(entry.Name) is { Count: > 0 } names)
            {
                visit(new ArchiveEntry(names, isDirectory, entry.Length), isDirectory ? null : entry.DataStream ?? Stream.Null);
            }
        }

        return skipped;
    }

    /// <summary>Windows writes some archives with its own separators.</summary>
    private static List<string> Split(string path)
    {
        var names = new List<string>();
        foreach (string part in path.Split('/', '\\'))
        {
            if (part is "" or ".")
            {
                continue;
            }

            if (part == "..")
            {
                throw new InvalidDataException("A file in the archive wants to be outside of it. Nothing was unpacked.");
            }

            names.Add(CleanName(part));
        }

        return names.Count <= MaximumDepth ? names : throw new InvalidDataException("The directories in the archive are too deep.");
    }

    private static string CleanName(string name)
    {
        const string Forbidden = "\\/:*?\"<>|";
        const int LongestName = 200;

        string clean = string.Concat(name.Select(static character => char.IsControl(character) || Forbidden.Contains(character, StringComparison.Ordinal) ? '_' : character));
        clean = clean[..Math.Min(clean.Length, LongestName)].TrimEnd('.', ' ');
        return clean.Length > 0 ? clean : "_";
    }

    private static Kind GetKind(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || name.EndsWith(PackageManager.FileEnding, StringComparison.OrdinalIgnoreCase) ? Kind.Zip
            : name.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tgz", StringComparison.OrdinalIgnoreCase) ? Kind.PackedTar
            : name.EndsWith(".tar", StringComparison.OrdinalIgnoreCase) ? Kind.Tar
            : name.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? Kind.Gz
            : Kind.None;
    }

    private enum Kind
    {
        None,
        Zip,
        Tar,
        PackedTar,
        Gz,
    }
}
