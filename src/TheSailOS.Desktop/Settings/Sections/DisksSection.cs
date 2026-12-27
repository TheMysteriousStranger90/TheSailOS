using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Settings.Rows;

namespace TheSailOS.Desktop.Settings.Sections;

/// <summary>Only shows the disks. What erases one belongs to <c>setupdisk</c>, which asks for its name.</summary>
public sealed class DisksSection : SettingsSection
{
    private readonly HeadingRow _heading;
    private IReadOnlyList<DiskInfo> _disks = [];
    private VolumeSpace? _space;

    public DisksSection(SettingsViewModel owner)
        : base(owner)
    {
        Add(new InfoRow(
            texts => new SettingText(texts.Settings.SystemVolume.Title, Runtime.System.IsLive ? texts.LiveHint : ""),
            () => _space is { } space ? TextSet.Format(Texts.FreeSpace, space.Free / (1024 * 1024), space.Total / (1024 * 1024)) : "…"));
        _heading = Add(new HeadingRow(static texts => texts.Settings.DiskList));
    }

    /// <summary>Looking at all partitions takes a while, so it is done once for each visit.</summary>
    public override void OnShown() => _ = Owner.RunAsync(() =>
    {
        lock (Runtime.System.Store.SyncRoot)
        {
            _space = Runtime.Disks.GetSpace();
            _disks = Runtime.Disks.GetDisks();
        }
    });

    public override void Refresh()
    {
        Sync(_heading, string.Join('\n', _disks.Select(disk => $"{disk.Name} {disk.Size} {string.Join(' ', disk.Partitions)}")), CreateRows);
        base.Refresh();
    }

    private IEnumerable<SettingRow> CreateRows()
    {
        foreach (DiskInfo disk in _disks)
        {
            yield return new InfoRow(texts => new SettingText(disk.Name, disk.Partitions.Count == 0 ? texts.Settings.EmptyDisk : ""), () => FormatSize(disk.Size));
            foreach (PartitionInfo partition in disk.Partitions)
            {
                yield return new InfoRow(
                    texts => new SettingText($"{disk.Name} / {partition.Name}", partition.Use switch
                    {
                        PartitionUse.RunningSystem => texts.Settings.RunningSystem,
                        PartitionUse.Boot => texts.Settings.BootPartition,
                        PartitionUse.AnotherSystem => texts.Settings.AnotherSystem,
                        _ => texts.Settings.OtherPartition,
                    }),
                    () => FormatSize(partition.Size));
            }
        }
    }
}
