using TheSailOS.Core.Storage;
using TheSailOS.Core.History;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.TimeTravel;

/// <summary>A file as it was at the chosen moment.</summary>
public sealed class PastEntryViewModel(PastEntry entry, AppTextSet texts)
{
    public PastEntry Entry => entry;

    public string Name => entry.Path.Name;

    /// <summary>For tests.</summary>
    public string Id => "past-" + Name;

    public string Icon => entry.IsDirectory ? "Folder" : FileKinds.GetIcon(FileKinds.Get(entry.Path.Name));

    public string SizeText => entry.IsDirectory ? "" : ByteText.Format(entry.Size);

    public bool IsDifferent => entry.State != PastState.Same;

    public string StateText => entry switch
    {
        { IsLost: true } => texts.NotKept,
        { State: PastState.Changed } => texts.PastChanged,
        { State: PastState.Gone } => texts.PastGone,
        _ => "",
    };
}
