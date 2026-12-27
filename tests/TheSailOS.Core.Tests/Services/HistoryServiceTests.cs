using TheSailOS.Core.History;
using TheSailOS.Core.Security;
using TheSailOS.Core.Services;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Services;

public sealed class HistoryServiceTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");
    private readonly HistoryService _service;

    public HistoryServiceTests() => _service = new HistoryService(_shell.System, new SpaceMeter(_shell.System.Store, new FakeDisks()));

    private int Snapshots => _shell.System.History.Steps.Count(step => step.IsSnapshot && step.User == Identity.SystemName);

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Check_AfterTheInterval_TakesASnapshotIfSomethingChanged()
    {
        _service.Check();
        Assert.Equal(0, Snapshots);

        _shell.Execute("echo one > a.txt");
        _service.Check();
        _service.Check();
        Assert.Equal(1, Snapshots);

        _shell.Volume.Clock.Advance(TimeSpan.FromHours(25));
        _service.Check();
        Assert.Equal(1, Snapshots);

        _shell.Execute("echo two > a.txt");
        _service.Check();
        Assert.Equal(2, Snapshots);
        Assert.Contains(_shell.System.TimeMachine.GetSteps(_shell.Session!.Identity), step => step.IsSnapshot);
    }

    [Fact]
    public void Check_SwitchedOff_TakesNone()
    {
        _shell.System.Settings.Set("history.snapshot-hours", 0);
        _shell.Execute("echo one > a.txt");

        _service.Check();

        Assert.Equal(0, Snapshots);
    }

    [Fact]
    public void Prepare_LimitsTheRoomToTheDisk()
    {
        _shell.System.Settings.Set("history.max-mebibytes", 4096);

        _service.Prepare();

        Assert.Equal(511L * 1024 * 1024 / 4, _shell.System.History.MaximumBytes);
    }
}
