using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeProbe : ISystemProbe
{
    public int ProcessorCount => 1;

    public TimeSpan BusyTime { get; set; } = TimeSpan.FromSeconds(1);

    public TimeSpan Uptime { get; set; } = TimeSpan.FromMinutes(61);

    public long TotalMemory => 2L << 30;

    public long FreeMemory { get; set; } = 1L << 30;

    public uint CurrentThreadId => (uint)Environment.CurrentManagedThreadId;

    public TimeSpan? GetProcessorTime(uint threadId) => TimeSpan.FromSeconds(2);

    public IReadOnlyList<DeviceEntry> GetDevices() =>
    [
        Create("pci:0000:00:00.0", "8086:29c0 class 06.00.00", DeviceState.NoDriver),
        Create("pci:0000:00:02.0", "8086:10d3 class 02.00.00", DeviceState.Works, "E1000EDriver"),
        Create("pci:0000:00:05.0", "10de:1c82 class 03.00.00", DeviceState.NoDriver),
        Create("pci:0000:00:06.0", "8086:46a6 class 03.00.00", DeviceState.Refused, "IntelGraphicsDriver", "no surface to draw into"),
        Create("usb:1-1:0", "0951:1666 class 00.00.00 interface 0 class 08.06.50", DeviceState.Works, "UsbMassStorageDriver"),
        Create("ps2:kbd", "port kbd", DeviceState.Works, "Ps2KeyboardDriver"),
    ];

    private static DeviceEntry Create(string path, string description, DeviceState state, string? driver = null, string? reason = null) =>
        new(path, description, DeviceEntry.Classify(path[..path.IndexOf(':', StringComparison.Ordinal)], description), state, driver, reason);
}
