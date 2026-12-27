using TheSailOS.Core.Processes;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Processes;

public sealed class LoadMeterTests
{
    [Theory]
    [InlineData(500, 50)]
    [InlineData(0, 0)]
    [InlineData(5000, 100)]
    public void Measure_BusyForAPartOfASecond_GivesPercent(int busyMilliseconds, double expected)
    {
        var probe = new FakeProbe();
        var meter = new LoadMeter(new ProcessTable(probe, new FakeClock()));
        probe.Uptime += TimeSpan.FromSeconds(1);
        probe.BusyTime += TimeSpan.FromMilliseconds(busyMilliseconds);

        LoadSample sample = meter.Measure();

        Assert.Equal(expected, sample.ProcessorPercent, precision: 3);
        Assert.Equal(1L << 30, sample.UsedMemory);
        Assert.Equal(2L << 30, sample.TotalMemory);
        Assert.Empty(sample.Processes);
        Assert.Equal(0, meter.Measure().ProcessorPercent);
    }
}
