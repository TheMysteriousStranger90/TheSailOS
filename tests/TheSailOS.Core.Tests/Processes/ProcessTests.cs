using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Processes;

public sealed class ProcessTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Start_BodyThrows_ReportsTheFailureAndForgetsTheProcess()
    {
        SailProcess process = _shell.Runtime.Processes.Start("bad", "anna", ProcessKind.Job, _ => throw new InvalidOperationException("broken"));

        Assert.True(SpinWait.SpinUntil(() => _shell.Runtime.Processes.Processes.Count == 0, TimeSpan.FromSeconds(30)));
        Assert.True(process.IsFinished);
        Assert.Equal("broken", process.Failure?.Message);
    }

    [Fact]
    public void ProcessCommand_ListsJobsWithoutTheirArguments()
    {
        _shell.Execute("sleep 60 &");

        Assert.Equal(ExitCode.Success, _shell.Execute("ps"));

        Assert.Contains("sleep", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("60", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ProcessCommand_Stop_WorksForTheOwnerAndAdministratorsOnly()
    {
        _shell.LogInAs("root").Execute("sleep 60 &");
        int id = _shell.Runtime.Processes.Processes[0].Id;

        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute($"process stop {id}"));
        Assert.Equal(ExitCode.Success, _shell.Execute($"process info {id}"));
        Assert.Equal(ExitCode.Success, _shell.LogInAs("root").Execute($"process stop {id}"));
        Assert.True(SpinWait.SpinUntil(() => _shell.Runtime.Processes.Processes.Count == 0, TimeSpan.FromSeconds(30)));
        Assert.Equal(ExitCode.Failure, _shell.Execute($"process stop {id}"));
    }

    [Fact]
    public void ServiceCommand_StopsStartsAndRemembersWhatIsDisabled()
    {
        _shell.LogInAs("root");
        _shell.Runtime.Services.StartAll();

        Assert.Equal(ExitCode.Success, _shell.Execute("service stop scheduler"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("service stop scheduler"));
        Assert.Equal(ExitCode.Success, _shell.Execute("service start scheduler"));
        Assert.Equal(ExitCode.Success, _shell.Execute("service disable network"));
        Assert.Equal(ExitCode.Success, _shell.Execute("service restart scheduler"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("service start nothing"));

        var later = new TheSailOS.Core.Services.ServiceManager(_shell.System.Store, _shell.Runtime.Processes, _shell.System.Log);
        foreach (TheSailOS.Core.Services.SystemService service in _shell.Runtime.Services.Services)
        {
            later.Register(service);
        }

        Assert.False(later.IsEnabled("NETWORK"));
        Assert.True(later.IsEnabled("scheduler"));
        Assert.False(later.IsEnabled("telnet"));
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("service stop scheduler"));
    }

    [Fact]
    public void SessionCommand_Kill_EndsOwnSessionsOnlyUnlessAdministrator()
    {
        var other = new ShellSession(_shell.System.Users, "root");
        SessionEntry entry = _shell.Runtime.Sessions.Add(other, console: 2);

        Assert.Equal(ExitCode.Success, _shell.Execute("session"));
        Assert.Contains("root", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Denied, _shell.Execute($"session kill {entry.Id}"));
        Assert.True(other.IsActive);
        Assert.Equal(ExitCode.Success, _shell.LogInAs("root").Execute($"session kill {entry.Id}"));
        Assert.False(other.IsActive);
    }

    /// <summary>With several consoles, guesses made at the same time must be counted one by one.</summary>
    [Fact]
    public void Login_ParallelGuesses_LockAfterFive()
    {
        Parallel.For(0, 20, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => _shell.System.Authenticator.Login("anna", $"guess number {i}"));

        Assert.Equal(5, _shell.System.Users.Get("anna").Failures);
    }

    [Fact]
    public void CreateFirstAdministrator_OnTwoConsoles_SucceedsOnce()
    {
        using var empty = new ShellHarness(withUsers: false);
        empty.System.Users.CreateFirstAdministrator("first", "over the horizon");

        Assert.Throws<InvalidOperationException>(() => empty.System.Users.CreateFirstAdministrator("second", "over the horizon"));
        Assert.Single(empty.System.Users.Accounts);
    }

    [Fact]
    public void ProcessorAndUptime_PrintSomething()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute("cpu"));
        Assert.Contains("Processor:", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Success, _shell.Execute("uptime"));
        Assert.Equal("1h1m\n", _shell.Output);
    }
}
