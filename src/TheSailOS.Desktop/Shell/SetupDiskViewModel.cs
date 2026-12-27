using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell;

/// <summary>A disk to choose for the system.</summary>
/// <param name="disk">The disk.</param>
/// <param name="localizer">The language.</param>
/// <param name="select">Chooses it.</param>
public sealed partial class SetupDiskViewModel(DiskInfo disk, Localizer localizer, Action<SetupDiskViewModel> select) : ObservableObject
{
    public string Name => disk.Name;

    /// <summary>The size and what would be lost.</summary>
    public string Text => $"{ByteText.Format(disk.Size)}, {Contents}";

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    private string Contents =>
        disk.Partitions.Count == 0 ? localizer.Current.SetupEmpty
        : disk.Partitions.Any(partition => partition.Use == PartitionUse.AnotherSystem) ? localizer.Current.SetupAnotherSystem
        : TextSet.Format(localizer.Current.SetupPartitions, disk.Partitions.Count);

    public void Refresh() => OnPropertyChanged(nameof(Text));

    [RelayCommand]
    private void Select() => select(this);
}
