using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class ScriptTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Run_Script_GetsArgumentsAndDoesNotChangeTheCaller()
    {
        Script("greet.sail", "# says hello\r\necho $0 $# $1 \"$@\"\r\nx=changed\r\ncd /\r\nexit 3\r\necho never\r\n");

        Prints("greet.sail 2 a b a b c\nkept 3 /Home/anna\n", "x=kept; run greet.sail 'a b' c; echo $x $? $PWD");
    }

    [Fact]
    public void QuotedArguments_StayApart()
    {
        Script("count.sail", "echo $#");
        Script("pass.sail", "run count.sail \"$@\"; run count.sail $@; run count.sail \"$*\"");

        Prints("2\n3\n1\n", "run pass.sail 'a b' c");
    }

    [Fact]
    public void Path_NeedsThePermissionToExecute()
    {
        Script("hi.sail", "echo hi");

        Assert.Equal(ExitCode.Denied, _shell.Execute("./hi.sail"));
        Prints("hi\nhi\n", "chmod +x hi.sail; ./hi.sail; hi.sail");
        Assert.Equal(ExitCode.Failure, _shell.Execute("./missing.sail"));
    }

    [Fact]
    public void Source_ChangesTheSession()
    {
        Script("vars.sail", "x=new; cd /Home");

        Prints("new /Home\n", "source vars.sail; echo $x $PWD");
    }

    [Fact]
    public void Script_ThatCallsItself_IsStopped()
    {
        Script("loop.sail", "run loop.sail");

        Assert.Equal(ExitCode.Failure, _shell.Execute("run loop.sail"));
        Assert.Contains("nested", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Script_WithASyntaxError_NamesTheLineAndRunsNothing()
    {
        Script("bad.sail", "echo start\nif true\necho x\nfi\n");

        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("run bad.sail"));
        Assert.Contains("bad.sail, line 4", _shell.Error, StringComparison.Ordinal);
        Assert.Empty(_shell.Output);
    }

    [Fact]
    public void Script_HasNoMoreRightsThanItsUser()
    {
        Script("attack.sail", "read /System/users.db; useradmin grant anna; echo $?");
        _shell.Execute("run attack.sail");

        Assert.Equal("126\n", _shell.Output);
        Assert.False(_shell.System.Users.Get("anna").Identity.IsAdministrator);
    }

    [Fact]
    public void Aliases_AddArgumentsAndSurviveALogin()
    {
        Prints("", "alias say='echo hey'; alias ls 'ls -1'; alias upper='sort | tr a-z A-Z'");
        Prints("hey you\n", "say you");
        Prints("Documents\nDownloads\n", "ls");
        Prints("A\nB\n", "echo -n 'b\na' | upper");
        Prints("say x\n", "echo say x");

        ShellSession later = new(_shell.System.Users, "anna");
        UserShellFiles.Load(_shell.System.Files, later);
        Assert.Equal("echo hey", later.Aliases["SAY"]);

        Prints("", "unalias say");
        Assert.Equal(ExitCode.CommandNotFound, _shell.Execute("say you"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("alias bad='echo ('"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("alias 'a b'=ls"));
    }

    [Fact]
    public void Job_RunsApartAndIsCollectedByWait()
    {
        _shell.Execute("for i in 1 2; do sleep 0.05; echo $i; done > /Home/anna/out & echo first");
        Assert.EndsWith("\nfirst\n", _shell.Output, StringComparison.Ordinal);

        Prints("", "wait");
        Prints("1\n2\n", "cat out");
        _shell.Execute("sleep 0.01; exit 4 &");
        Assert.Equal(4, WaitForJob());
        Assert.True(_shell.Session!.IsActive);
    }

    [Fact]
    public void Job_IsEndedByKillAndByLogout()
    {
        _shell.Execute("while true; do x=1; done & while true; do sleep 1; done &");
        IReadOnlyList<TheSailOS.Core.Shell.Execution.ShellJob> jobs = _shell.Session!.Jobs.Jobs;
        Assert.Equal(2, jobs.Count);

        _shell.Execute("kill 1");
        Assert.True(SpinWait.SpinUntil(() => jobs[0].IsFinished, TimeSpan.FromSeconds(30)));
        Assert.False(jobs[1].IsFinished);
        _shell.Execute("logout");
        Assert.True(SpinWait.SpinUntil(() => jobs[1].IsFinished, TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void Job_ThatAsksAQuestion_FailsInsteadOfWaiting()
    {
        _shell.Execute("ask name &");

        Assert.Equal(ExitCode.Failure, WaitForJob());
        Assert.Contains("cannot ask", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Jobs_AreLimited()
    {
        _shell.Execute("for i in 1 2 3 4 5 6 7 8 9; do sleep 60 & done");

        Assert.Contains("already 8 jobs", _shell.Error, StringComparison.Ordinal);
        _shell.Session!.End();
    }

    private int WaitForJob() => _shell.Execute("wait 1");

    private void Script(string name, string text) => _shell.Volume.WriteFile($"/Home/anna/{name}", text);

    private void Prints(string expected, string line)
    {
        _shell.Execute(line);
        Assert.Empty(_shell.Error);
        Assert.Equal(expected, _shell.Output);
    }
}
