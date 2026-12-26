using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Processes;

public sealed class DeviceTests
{
    [Theory]
    [InlineData("pci", "8086:10d3 class 02.00.00", DeviceKind.Network)]
    [InlineData("pci", "8086:2922 class 01.06.01", DeviceKind.Storage)]
    [InlineData("pci", "8086:293e class 04.03.00", DeviceKind.Sound)]
    [InlineData("pci", "1b36:000d class 0c.03.30", DeviceKind.Usb)]
    [InlineData("pci", "8086:2930 class 0c.05.00", DeviceKind.Board)]
    [InlineData("usb", "0627:0001 class 00.00.00 interface 0 class 03.01.02", DeviceKind.Mouse)]
    [InlineData("usb", "0627:0001 class 00.00.00 interface 0 class 03.01.01", DeviceKind.Keyboard)]
    [InlineData("ps2", "port aux", DeviceKind.Mouse)]
    [InlineData("virtio", "type 1 (network)", DeviceKind.Network)]
    [InlineData("platform", "compatible pnp0303", DeviceKind.Board)]
    [InlineData("mars", "nobody knows", DeviceKind.Other)]
    [InlineData("pci", "nonsense", DeviceKind.Other)]
    public void Classify_NumbersOfTheClass_TellWhatItIsFor(string bus, string description, DeviceKind kind) =>
        Assert.Equal(kind, DeviceEntry.Classify(bus, description));

    [Fact]
    public void Devices_WithoutOptions_ShowsWhatMatters()
    {
        using var shell = new ShellHarness();
        shell.LogInAs("anna");

        Assert.Equal(0, shell.Execute("devices"));
        Assert.Contains("Intel 8086:10d3", shell.Output, StringComparison.Ordinal);
        Assert.Contains("Kingston 0951:1666", shell.Output, StringComparison.Ordinal);
        Assert.Contains("NVIDIA 10de:1c82", shell.Output, StringComparison.Ordinal);
        Assert.Contains("refused by IntelGraphicsDriver: no surface", shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("29c0", shell.Output, StringComparison.Ordinal);

        Assert.Equal(0, shell.Execute("devices -a"));
        Assert.Contains("29c0", shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.InvalidUsage, shell.Execute("devices all"));
    }
}
