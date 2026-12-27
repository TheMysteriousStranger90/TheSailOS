using TheSailOS.Core.Preferences;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests.Shell;

public sealed class SetupViewModelTests : IDisposable
{
    private readonly TestDesktop _test = new(withUsers: false, isLive: true);

    public SetupViewModelTests() => SynchronizationContext.SetSynchronizationContext(null);

    [Fact]
    public void Start_LiveWithoutAFreeDisk_ShowsTheDesktopAtOnce()
    {
        _test.Disks.HasFreeDisk = false;

        var root = new RootViewModel(_test.Context);

        Assert.Null(root.Setup);
        Assert.NotNull(root.Desktop);
    }

    [Fact]
    public void Start_LiveWithAFreeDisk_AsksBeforeTheDesktop()
    {
        var root = new RootViewModel(_test.Context);

        Assert.Null(root.Desktop);
        Assert.Equal("sata1", Assert.Single(root.Setup!.Disks).Name);
        Assert.True(root.Setup.HasSelected);
        Assert.Contains("desktop setup", _test.Log);
    }

    [Fact]
    public void Start_InstalledSystem_DoesNotAsk()
    {
        using var installed = new TestDesktop();

        Assert.Null(new RootViewModel(installed.Context).Setup);
    }

    [Theory]
    [InlineData("")]
    [InlineData("sata0")]
    [InlineData("sata")]
    public void SetUp_NameNotTyped_IsNotPossible(string typed)
    {
        SetupViewModel setup = new RootViewModel(_test.Context).Setup!;

        setup.Typed = typed;

        Assert.False(setup.SetUpCommand.CanExecute(null));
        Assert.Null(_test.Disks.SetUpDisk);
    }

    [Fact]
    public async Task SetUp_NameTyped_ErasesTheDiskAndRestarts()
    {
        var root = new RootViewModel(_test.Context);
        SetupViewModel setup = root.Setup!;
        setup.Typed = "sata1";

        await setup.SetUpCommand.ExecuteAsync(null);

        Assert.Equal("sata1", _test.Disks.SetUpDisk);
        Assert.True(setup.IsDone);
        Assert.True(setup.IsBootable);
        Assert.Null(root.Desktop);
        await setup.RestartCommand.ExecuteAsync(null);
        Assert.Equal("restart", _test.PowerCall);
    }

    [Fact]
    public async Task SetUp_WithoutTheDisc_SaysThatItIsStillNeeded()
    {
        _test.Disks.HasDisc = false;
        SetupViewModel setup = new RootViewModel(_test.Context).Setup!;
        setup.Typed = "sata1";

        await setup.SetUpCommand.ExecuteAsync(null);

        Assert.True(setup.IsDone);
        Assert.False(setup.IsBootable);
        Assert.Equal(_test.Context.Texts.SetupDone, setup.Hint);
    }

    [Fact]
    public async Task SetUp_DiskIsBroken_SaysSoAndCanBeTriedAgain()
    {
        _test.Disks.IsBroken = true;
        SetupViewModel setup = new RootViewModel(_test.Context).Setup!;
        setup.Typed = "sata1";

        await setup.SetUpCommand.ExecuteAsync(null);

        Assert.False(setup.IsDone);
        Assert.Equal("sata1 could not be formatted.", setup.Message);
        Assert.True(setup.GoOnCommand.CanExecute(null));
    }

    [Fact]
    public void GoOn_WithoutADisk_StartsTheDesktopAndErasesNothing()
    {
        var root = new RootViewModel(_test.Context);

        root.Setup!.GoOnCommand.Execute(null);

        Assert.Null(root.Setup);
        Assert.NotNull(root.Desktop);
        Assert.Null(_test.Disks.SetUpDisk);
    }

    [Fact]
    public void Disks_Stick_IsNotOffered()
    {
        // The computer may have started from it.
        using var stick = new FakeStick("SEA");
        _test.Disks.Sticks.Add(stick);

        Assert.DoesNotContain(new RootViewModel(_test.Context).Setup!.Disks, disk => disk.Name == stick.Disk);
    }

    [Fact]
    public void ChooseLanguage_Russian_ChangesEveryText()
    {
        SetupViewModel setup = new RootViewModel(_test.Context).Setup!;

        setup.ChooseLanguageCommand.Execute(InterfaceLanguage.Russian);

        Assert.Contains("sata1", setup.Warning, StringComparison.Ordinal);
        Assert.Contains("стёрто", setup.Warning, StringComparison.Ordinal);
        Assert.Contains("пустой", setup.Disks[0].Text, StringComparison.Ordinal);
    }

    public void Dispose() => _test.Dispose();
}
