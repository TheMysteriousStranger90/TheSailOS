using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps;

namespace TheSailOS.Desktop.Tests.Shell;

public sealed class LowMemoryTests : IDisposable
{
    private readonly LoggedInDesktop _desktop = new("anna", TemporarySystem.AnnaPassword);

    [Fact]
    public void ShowApplication_HardlyAnyMemory_SaysSoAndOpensNothing()
    {
        _desktop.Test.Probe.FreeMemory = 7L * 1024 * 1024;

        _desktop.Desktop.ShowApplication(AppCatalog.Find("calculator")!);

        Assert.Empty(_desktop.Desktop.Windows);
        Assert.Contains(_desktop.Desktop.Notifications.Items, item => item.Text.Contains(_desktop.Test.Context.Texts.Apps.NotEnoughMemory, StringComparison.Ordinal));
    }

    [Fact]
    public void ShowApplication_MemoryIsBack_OpensAgain()
    {
        _desktop.Test.Probe.FreeMemory = 7L * 1024 * 1024;
        _desktop.Desktop.ShowApplication(AppCatalog.Find("calculator")!);
        _desktop.Test.Probe.FreeMemory = 100L * 1024 * 1024;

        _desktop.Desktop.ShowApplication(AppCatalog.Find("calculator")!);

        Assert.Single(_desktop.Desktop.Windows);
    }

    public void Dispose() => _desktop.Dispose();
}
