using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>A line in the list of files.</summary>
/// <param name="entry">The file.</param>
/// <param name="name">What the user calls it.</param>
/// <param name="detail">Where it is, if that is not clear from the place.</param>
/// <param name="kindText">What it is.</param>
/// <param name="trash">Where it was, if it is in the trash.</param>
public sealed class FileItemViewModel(FileEntry entry, string name, string detail, string kindText, TrashItem? trash = null)
{
    public FileEntry Entry => entry;

    public TrashItem? Trash => trash;

    /// <summary>For tests.</summary>
    public string Id => "file-" + name;

    public string Name => name;

    public string Detail => detail;

    public string Icon => FileKinds.GetIcon(Kind);

    public FileKind Kind { get; } = FileKinds.Get(entry);

    public string KindText => kindText;

    public string SizeText => entry.IsDirectory ? "" : ByteText.Format(entry.Size);
}
