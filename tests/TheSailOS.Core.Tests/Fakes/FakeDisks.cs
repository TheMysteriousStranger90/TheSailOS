using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeDisks : IDiskControl
{
    private const ulong Mebibyte = 1024 * 1024;

    public IReadOnlyList<DiskInfo> GetDisks() =>
    [
        new("sata0", 512 * Mebibyte, [new PartitionInfo("sata0p1", 511 * Mebibyte, PartitionUse.RunningSystem)]),
        new("sata1", 64 * Mebibyte, []),
    ];

    /// <summary>What was erased.</summary>
    public string? SetUpDisk { get; private set; }

    public string? FindProblem(string name) => name == "sata1" ? null : "the running system is on it";

    public void SetUp(string name) => SetUpDisk = name;

    /// <summary>What is plugged in.</summary>
    public List<FakeStick> Sticks { get; } = [];

    public IReadOnlyList<MediaInfo> GetMedia()
    {
        lock (Sticks)
        {
            return [.. Sticks.Select(static stick => stick.Info)];
        }
    }

    public byte[] Read(MediaInfo media, ulong sector, int count) => ((FakeStick)media.Handle).Read(sector, count);

    public (string RootDirectory, bool IsReadOnly) Mount(MediaInfo media, MediaFormat format)
    {
        var stick = (FakeStick)media.Handle;
        stick.IsMounted = true;
        return (stick.Directory, media.Kind == MediaKind.Disc);
    }

    public void Unmount(string rootDirectory) => Sticks.Single(stick => stick.Directory == rootDirectory).IsMounted = false;

    public VolumeSpace GetSpace() => new("sata0p1", 511 * Mebibyte, FreeSpace);

    public ulong FreeSpace { get; set; } = 400 * Mebibyte;
}
