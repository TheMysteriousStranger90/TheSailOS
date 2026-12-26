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

    public VolumeSpace GetSpace() => new("sata0p1", 511 * Mebibyte, 400 * Mebibyte);
}
