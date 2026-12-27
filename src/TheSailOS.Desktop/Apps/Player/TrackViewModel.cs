using CommunityToolkit.Mvvm.ComponentModel;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Player;

/// <summary>A file in the list.</summary>
public sealed partial class TrackViewModel(FileEntry entry) : ObservableObject
{
    public SailPath Path => entry.Path;

    public string Title => global::System.IO.Path.GetFileNameWithoutExtension(entry.Name);

    /// <summary>For tests.</summary>
    public string Id => "track-" + entry.Name;

    public string SizeText => ByteText.Format(entry.Size);

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}
