using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>A stick or a disc in the list on the left. A click opens it.</summary>
public sealed partial class VolumeViewModel(FilesViewModel owner, VolumeEntry entry) : ObservableObject
{
    /// <summary>What is known about it now.</summary>
    public VolumeEntry Entry { get; private set; } = entry;

    public string Id => "volume-" + Entry.Name;

    public string EjectId => "eject-" + Entry.Name;

    public string Icon => Entry.Media.Kind == MediaKind.Disc ? "Disc" : "Stick";

    public string Title => Entry.Name;

    public string Size => ByteText.Format((long)Entry.Media.Size);

    public string EjectText => owner.L.Current.Apps.Eject;

    public bool IsOpen => Entry.IsOpen;

    public bool IsSelected => IsOpen && owner.Folder?.Location is { } location && location.IsWithin(Entry.Path);

    public void Update(VolumeEntry entry)
    {
        Entry = entry;
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private async Task OpenAsync()
    {
        if (owner.Folder is { } folder
            && await owner.UseVolumeAsync(volumes => volumes.Open(owner.Identity, Entry.Media.Id), owner.L.Current.Apps, Entry) is { } open)
        {
            folder.GoTo(open.Path);
        }
    }

    [RelayCommand]
    private async Task EjectAsync()
    {
        owner.Leave(Entry.Path);
        if (await owner.UseVolumeAsync(
            volumes =>
            {
                volumes.Eject(owner.Identity, Entry.Media.Id);
                return Entry;
            },
            owner.L.Current.Apps,
            Entry) is not null)
        {
            owner.Tell(TextSet.Format(owner.L.Current.Apps.CanBeTakenOut, Entry.Name));
        }
    }
}
