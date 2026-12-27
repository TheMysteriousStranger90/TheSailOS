using TheSailOS.Core.Applications.Highlighting;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>What a file probably is, by its name.</summary>
public static class FileKinds
{
    public static FileKind Get(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsDirectory ? FileKind.Folder : Get(entry.Name);
    }

    /// <param name="name">The name of a file, not of a directory.</param>
    public static FileKind Get(string name) => Path.GetExtension(name).ToUpperInvariant() switch
    {
        ".PNG" or ".JPG" or ".JPEG" => FileKind.Picture,
        ".WAV" => FileKind.Sound,
        ".SAIL" or ".SH" => FileKind.Script,
        ".TXT" or ".LOG" or ".CSV" => FileKind.Text,
        _ when PackageManager.IsPackage(name) => FileKind.Package,
        _ when ArchiveReader.IsArchive(name) => FileKind.Archive,
        _ => Highlighter.ForFile(name) is null ? FileKind.Other : FileKind.Text,
    };

    public static string GetIcon(FileKind kind) => kind switch
    {
        FileKind.Folder => "Folder",
        FileKind.Picture => "Picture",
        FileKind.Sound => "Sound",
        FileKind.Script => "Console",
        FileKind.Text => "Document",
        FileKind.Archive => "Archive",
        FileKind.Package => "Package",
        _ => "File",
    };
}
