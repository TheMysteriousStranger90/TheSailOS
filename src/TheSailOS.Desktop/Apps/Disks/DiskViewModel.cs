using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;

namespace TheSailOS.Desktop.Apps.Disks;

/// <summary>A disk with its partitions.</summary>
/// <param name="owner">The application.</param>
/// <param name="disk">The disk.</param>
/// <param name="problem">Why it cannot be set up, or <see langword="null"/>.</param>
public sealed partial class DiskViewModel(DisksViewModel owner, DiskInfo disk, string? problem)
{
    public string Name => disk.Name;

    public string SizeText => ByteText.Format(disk.Size);

    public IReadOnlyList<UsageViewModel> Partitions { get; } =
    [
        .. disk.Partitions.Select(partition => new UsageViewModel(
            partition.Name,
            partition.Use switch
            {
                PartitionUse.RunningSystem => owner.L.Current.Settings.RunningSystem,
                PartitionUse.Boot => owner.L.Current.Settings.BootPartition,
                PartitionUse.AnotherSystem => owner.L.Current.Settings.AnotherSystem,
                _ => owner.L.Current.Settings.OtherPartition,
            },
            partition.Size,
            disk.Size)),
    ];

    public bool IsEmpty => disk.Partitions.Count == 0;

    public bool CanSetUp => problem is null;

    public bool IsStick => disk.IsStick;

    public string FormatId => "format-" + disk.Name;

    /// <summary>For tests.</summary>
    public string SetUpId => "setup-" + disk.Name;

    [RelayCommand]
    private Task SetUpAsync() => owner.SetUpAsync(disk.Name);

    [RelayCommand]
    private Task FormatAsync(MediaFormat format) => owner.FormatAsync(disk.Name, format);
}
