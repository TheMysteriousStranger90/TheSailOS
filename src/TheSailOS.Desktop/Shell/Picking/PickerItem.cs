using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Shell.Picking;

/// <summary>A folder or a file in a <see cref="FilePickerViewModel"/>.</summary>
public sealed class PickerItem(FileEntry entry)
{
    public FileEntry Entry => entry;

    public string Name => entry.Name;

    public string Icon => FileKinds.GetIcon(FileKinds.Get(entry));

    public string SizeText => entry.IsDirectory ? "" : ByteText.Format(entry.Size);

    /// <summary>For tests.</summary>
    public string Id => "pick-" + entry.Name;
}
