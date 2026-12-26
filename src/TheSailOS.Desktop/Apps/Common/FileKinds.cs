using TheSailOS.Core.Applications.Highlighting;
using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>What a file probably is, by its name.</summary>
public static class FileKinds
{
    public static FileKind Get(FileEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsDirectory ? FileKind.Folder : Path.GetExtension(entry.Name).ToUpperInvariant() switch
        {
            ".PNG" => FileKind.Picture,
            ".WAV" => FileKind.Sound,
            ".SAIL" or ".SH" => FileKind.Script,
            ".TXT" or ".LOG" or ".CSV" => FileKind.Text,
            _ => Highlighter.ForFile(entry.Name) is null ? FileKind.Other : FileKind.Text,
        };
    }

    public static string GetIcon(FileKind kind) => kind switch
    {
        FileKind.Folder => "Folder",
        FileKind.Picture => "Picture",
        FileKind.Sound => "Sound",
        FileKind.Script => "Console",
        FileKind.Text => "Document",
        _ => "File",
    };
}
