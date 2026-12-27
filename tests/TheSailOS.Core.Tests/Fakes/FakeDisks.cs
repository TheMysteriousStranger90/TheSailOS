using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeDisks : IDiskControl
{
    private const ulong Mebibyte = 1024 * 1024;

    public IReadOnlyList<DiskInfo> GetDisks() =>
    [
        new("sata0", 512 * Mebibyte, [new PartitionInfo("sata0p1", 511 * Mebibyte, PartitionUse.RunningSystem)]),
        .. HasFreeDisk ? [new DiskInfo("sata1", 64 * Mebibyte, [])] : Array.Empty<DiskInfo>(),
        .. Sticks.Select(static stick => new DiskInfo(stick.Disk, stick.Info.Size, [new PartitionInfo(stick.Info.Id, stick.Info.Size, PartitionUse.Other)], IsStick: stick.Info.Kind == MediaKind.Usb)),
    ];

    /// <summary>Whether there is a disk a system could be put on.</summary>
    public bool HasFreeDisk { get; set; } = true;

    /// <summary>Fails when a disk is set up.</summary>
    public bool IsBroken { get; set; }

    /// <summary>What was erased as a stick.</summary>
    public (string Name, MediaFormat Format, string Label)? Formatted { get; private set; }

    public string? FindFormatProblem(string name) =>
        Sticks.FirstOrDefault(stick => stick.Disk == name) is not { } stick ? "it is no USB stick" : stick.IsMounted ? "it is open; 'eject' closes it" : null;

    public void Format(string name, MediaFormat format, string label) => Formatted = (name, format, label);

    /// <summary>What was erased.</summary>
    public string? SetUpDisk { get; private set; }

    public string? FindProblem(string name) => name == "sata1" || Sticks.Any(stick => stick.Disk == name) ? null : "the running system is on it";

    /// <summary>Whether the disc of TheSailOS is in the drive, so that a disk can be made to start the computer.</summary>
    public bool HasDisc { get; set; } = true;

    public bool HasBootMenu { get; set; }

    public (int Width, int Height)? BootScreen { get; private set; }

    /// <summary>Whether the disc has a newer system.</summary>
    public bool HasNewSystem { get; set; }

    public bool SetUp(string name, object gate, Action<int> report)
    {
        SetUpDisk = IsBroken ? throw new IOException("sata1 could not be formatted.") : name;
        report(50);
        report(100);
        return HasDisc;
    }

    public void SetBootScreen(int width, int height) => BootScreen = (width, height);

    public bool UpdateSystem(object gate, Action<int> report)
    {
        if (!HasBootMenu)
        {
            throw new InvalidOperationException("The computer does not start from the disk of this system.");
        }

        report(HasNewSystem ? 100 : 0);
        return HasNewSystem;
    }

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

    public VolumeMount Mount(MediaInfo media, MediaFormat format)
    {
        var stick = (FakeStick)media.Handle;
        stick.IsMounted = true;
        return new VolumeMount(stick.Directory, media.Kind == MediaKind.Disc || format == MediaFormat.Ext2ReadOnly, (_, name) => stick.Links.Contains(name));
    }

    public void Unmount(string rootDirectory) => Sticks.Single(stick => stick.Directory == rootDirectory).IsMounted = false;

    public VolumeSpace GetSpace()
    {
        SpaceRequests++;
        return new VolumeSpace("sata0p1", 511 * Mebibyte, FreeSpace);
    }

    /// <summary>How often the disk had to count.</summary>
    public int SpaceRequests { get; private set; }

    public ulong FreeSpace { get; set; } = 400 * Mebibyte;
}
