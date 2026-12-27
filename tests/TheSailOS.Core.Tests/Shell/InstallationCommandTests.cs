using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class InstallationCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("root");

    [Theory]
    [InlineData(true, "starts from sata1 now")]
    [InlineData(false, "still starts from the disc")]
    public void SetupDisk_NameTypedAgain_SaysWhatTheComputerStartsFrom(bool hasDisc, string expected)
    {
        _shell.Disks.HasDisc = hasDisc;

        Assert.Equal(ExitCode.Success, _shell.Execute("setupdisk sata1", "sata1"));

        Assert.Equal("sata1", _shell.Disks.SetUpDisk);
        Assert.Contains(expected, _shell.Output, StringComparison.Ordinal);
        Assert.Contains("100 %", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void SetupDisk_AnotherNameTyped_ErasesNothing()
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute("setupdisk sata1", "sata0"));
        Assert.Null(_shell.Disks.SetUpDisk);
    }

    [Theory]
    [InlineData(false, false, ExitCode.Failure, "does not start from the disk")]
    [InlineData(true, false, ExitCode.Success, "has this system already")]
    [InlineData(true, true, ExitCode.Success, "next start uses the new system")]
    public void UpdateSystem_Disc_SaysWhatHasHappened(bool isInstalled, bool isNew, int exitCode, string expected)
    {
        (_shell.Disks.HasBootMenu, _shell.Disks.HasNewSystem) = (isInstalled, isNew);

        Assert.Equal(exitCode, _shell.Execute("updatesystem"));
        Assert.Contains(expected, _shell.Seen, StringComparison.Ordinal);
    }

    [Fact]
    public void UpdateSystem_NoAdministrator_IsDenied()
    {
        _shell.LogInAs("anna");

        Assert.Equal(ExitCode.Denied, _shell.Execute("updatesystem"));
    }

    [Fact]
    public void Settings_SizeOfTheScreen_GoesIntoTheMenuOfTheBootLoaderAndBack()
    {
        _shell.Disks.HasBootMenu = true;

        _shell.Execute("settings screen.width 1600; settings screen.height 900");
        Assert.Equal((1600, 900), _shell.Disks.BootScreen);

        // The time machine takes the settings back, and the menu follows.
        Assert.Equal(ExitCode.Success, _shell.Execute("undo; undo"));
        Assert.Equal((0, 0), _shell.Disks.BootScreen);
    }

    [Fact]
    public void Settings_ComputerStartsFromTheDisc_NothingIsWritten()
    {
        _shell.Execute("settings screen.width 1600");

        Assert.Null(_shell.Disks.BootScreen);
    }

    public void Dispose() => _shell.Dispose();
}
