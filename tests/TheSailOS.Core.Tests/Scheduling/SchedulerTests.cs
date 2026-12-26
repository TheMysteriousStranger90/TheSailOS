using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Scheduling;

public sealed class SchedulerTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public SchedulerTests() => _shell.Runtime.Services.Start("scheduler");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Task_RunsWithTheRightsOfItsOwnerAndKeepsTheOutput()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute("schedule add 'every 10m' 'whoami; read /System/users.db; echo $? > result'"));
        _shell.Runtime.Sessions.Add(_shell.Session!, 1);

        _shell.Volume.Clock.Advance(TimeSpan.FromMinutes(11));

        ScheduledTask task = Assert.Single(_shell.Runtime.Tasks.GetVisible(_shell.Session!.Identity));
        Wait(() => task.LastExitCode is not null && !task.IsRunning);
        Assert.Equal("126\n", _shell.Volume.ReadFile("/Home/anna/result"));
        Assert.StartsWith("anna (users)\n", _shell.Volume.ReadFile($"/Home/anna/.tasks/{task.Id}.txt"), StringComparison.Ordinal);
        Assert.Equal(_shell.Volume.Clock.GetUtcNow() + TimeSpan.FromMinutes(10), task.NextRun);
    }

    [Fact]
    public void Task_ThatFails_TellsTheOwner()
    {
        _shell.Runtime.Sessions.Add(_shell.Session!, 1);
        _shell.Execute("schedule add 'at 2026-12-25 12:05' 'exit 3'");
        _shell.Volume.Clock.Advance(TimeSpan.FromMinutes(6));

        Wait(() => !_shell.Session!.Messages.IsEmpty);

        Assert.Contains("exit code 3", _shell.Session!.Messages.First(), StringComparison.Ordinal);
        Wait(() => _shell.Runtime.Tasks.GetVisible(_shell.Session.Identity).Count == 0);
    }

    [Fact]
    public void Tasks_AreVisibleToTheirOwnerAndAdministratorsOnly()
    {
        _shell.LogInAs("root").Execute("schedule add 'daily 03:00' 'echo secret'");

        _shell.LogInAs("anna").Execute("schedule");
        Assert.Empty(_shell.Output);
        Assert.Equal(ExitCode.Failure, _shell.Execute("schedule remove 1"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("schedule run 1"));
        Assert.Equal(ExitCode.Success, _shell.LogInAs("root").Execute("schedule remove 1"));
    }

    [Fact]
    public void Tasks_SurviveARestartAndFollowTheirOwner()
    {
        _shell.Execute("schedule add 'daily 03:00' 'echo one'; schedule add startup 'echo two'");
        _shell.Execute("changeusername annabel");

        var later = new TaskTable(_shell.System.Store, _shell.Volume.Clock);
        IReadOnlyList<ScheduledTask> tasks = later.GetVisible(_shell.Session!.Identity);
        Assert.Equal(["echo one", "echo two"], tasks.Select(task => task.Command));
        Assert.Equal(_shell.Volume.Clock.GetUtcNow(), tasks[1].NextRun);

        _shell.LogInAs("root").Execute("deleteuser annabel", "yes");
        Assert.Empty(new TaskTable(_shell.System.Store, _shell.Volume.Clock).GetVisible(_shell.Session!.Identity));
    }

    [Theory]
    [InlineData("schedule add 'daily 03:00' 'echo ('")]
    [InlineData("schedule add 'daily 03:00' ''")]
    [InlineData("schedule add sometimes 'echo a'")]
    public void Schedule_InvalidTask_IsRefused(string line)
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute(line));
    }

    [Fact]
    public void Timer_RunsOut_NotifiesItsOwnerWithATone()
    {
        _shell.Runtime.Sessions.Add(_shell.Session!, 1);
        Assert.Equal(ExitCode.Success, _shell.Execute("timer 5m tea is ready; timer 1h"));
        _shell.Volume.Clock.Advance(TimeSpan.FromMinutes(5));

        Wait(() => !_shell.Session!.Messages.IsEmpty);

        Assert.Equal("Timer 1: tea is ready", _shell.Session!.Messages.First());
        Wait(() => _shell.Sound.Started == 1);
        _shell.Execute("timer");
        Assert.Contains("in 55m", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.LogInAs("root").Execute("timer stop 2"));
        Assert.Equal(ExitCode.Success, _shell.LogInAs("anna").Execute("timer stop 2"));
    }

    private static void Wait(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(30)));
}
