using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>A place in the list on the left.</summary>
/// <param name="owner">The application.</param>
/// <param name="id">For tests.</param>
/// <param name="icon">Its outline.</param>
/// <param name="title">Its name now.</param>
/// <param name="location">Where it is, or <see langword="null"/> for the trash.</param>
public sealed partial class PlaceViewModel(FilesViewModel owner, string id, string icon, Func<string> title, SailPath? location) : ObservableObject
{
    public string Id => id;

    public string Icon => icon;

    public string Title => title();

    public bool IsSelected => owner.Folder is { } folder && folder.Location == location;

    public void Refresh() => OnPropertyChanged(string.Empty);

    [RelayCommand]
    private void Open() => owner.Folder?.GoTo(location);
}
