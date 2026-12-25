using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Tests.Fakes;

internal sealed class FakeProbe : ISystemProbe
{
    public int ProcessorCount => 1;

    public TimeSpan BusyTime => TimeSpan.FromSeconds(1);

    public TimeSpan Uptime => TimeSpan.FromMinutes(61);

    public long FreeMemory { get; set; } = 1L << 30;

    public uint CurrentThreadId => (uint)Environment.CurrentManagedThreadId;

    public TimeSpan? GetProcessorTime(uint threadId) => TimeSpan.FromSeconds(2);
}
