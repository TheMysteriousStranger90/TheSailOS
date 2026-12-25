using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Tests.Shell;

public sealed class InteractiveShellTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");
    private readonly FakeScreen _screen = new(80, 25);

    public void Dispose() => _shell.Dispose();

    [Theory]
    [InlineData("who", "whoami")]
    [InlineData("CHA", "changepassword|changeusername")]
    [InlineData("ls | gre", "grep")]
    [InlineData("if tes", "test")]
    [InlineData("x=1 ech", "echo")]
    [InlineData("help chm", "chmod")]
    [InlineData("deleteu", "")]
    [InlineData("read no", "notes.txt")]
    [InlineData("read ~/no", "~/notes.txt")]
    [InlineData("read DOC", "Documents/")]
    [InlineData("read Documents/", "Documents/plan.txt")]
    [InlineData("cd ", "Documents/|Downloads/|my\\ files/")]
    [InlineData("cd my", "my\\ files/")]
    [InlineData("cd my\\ f", "my\\ files/")]
    [InlineData("cd \"my f", "\"my files/")]
    [InlineData("read 'no", "'notes.txt'")]
    [InlineData("ls > no", "notes.txt")]
    [InlineData("read .pro", ".profile")]
    [InlineData("read /System/", "")]
    [InlineData("read /Home/root/", "")]
    [InlineData("echo $US", "USER")]
    [InlineData("echo \"$HO", "HOME")]
    [InlineData("hel", "hello|help")]
    public void Complete_Word_OffersWhatFits(string line, string expected)
    {
        _shell.Execute("mkdir 'my files'; create notes.txt Documents/plan.txt .profile; alias hello='echo hi'");

        Completion? completion = new CommandCompleter(_shell.Registry, _shell.System.Files).Complete(line, line.Length, _shell.Session!);

        Assert.Equal(expected, string.Join('|', completion!.Candidates.Select(candidate => candidate.Text)));
    }

    [Fact]
    public void RunOne_UnfinishedCommand_AsksForMoreLines()
    {
        InteractiveShell shell = Create();
        _screen.Type("for i in 1 2\ndo echo \"$i\ndone\"; done\n");

        Assert.Equal(ExitCode.Success, shell.RunOne(_shell.Session!));

        Assert.Equal("1\ndone\n2\ndone\n", _shell.Output);
        Assert.Equal("anna ~> for i in 1 2\n> do echo \"$i\n> done\"; done", _screen.Text);
    }

    [Fact]
    public void History_SurvivesALoginButKeepsNoPasswords()
    {
        InteractiveShell shell = Create();
        _shell.LogInAs("root");
        foreach (string line in new[]
        {
            "echo one", "echo one", " echo hidden", "createuser boris hunter2secret", "changepassword hunter2secret",
            "login anna hunter2secret", "passwd hunter2secret", "hunter2secret", "echo two",
        })
        {
            _screen.Type(line + "\n");
            shell.RunOne(_shell.Session!);
        }

        Assert.Equal(["echo one", "hunter2secret", "echo two"], _shell.Session!.History.Entries);
        Assert.Equal("echo one\necho two\n", _shell.Volume.ReadFile("/Home/root/.history"));

        _shell.LogInAs("root");
        shell.Start(_shell.Session!);
        _screen.Press(ConsoleKey.UpArrow).Type("\n");
        shell.RunOne(_shell.Session!);
        Assert.EndsWith("two\n", _shell.Output, StringComparison.Ordinal);
        Assert.Throws<UnauthorizedAccessException>(() =>
            _shell.System.Files.ReadAllBytes(_shell.System.Users.Get("anna").Identity, Storage.TemporaryVolume.Path("/Home/root/.history")));
    }

    [Fact]
    public void Start_Profile_RunsInTheSession()
    {
        _shell.Execute("echo 'greeting=ahoy; alias hi=\"echo $greeting\"' > .profile");
        _shell.LogInAs("anna");

        Create().Start(_shell.Session!);

        Assert.Equal(ExitCode.Success, _shell.Execute("hi"));
        Assert.Equal("ahoy\n", _shell.Output);
    }

    [Fact]
    public void RunOne_FinishedJob_IsReportedOnce()
    {
        InteractiveShell shell = Create();
        _screen.Type("echo from the job &\n\n\n");
        shell.RunOne(_shell.Session!);
        Assert.True(SpinWait.SpinUntil(() => _shell.Session!.Jobs.Jobs[0].IsFinished, TimeSpan.FromSeconds(5)));

        Assert.Null(shell.RunOne(_shell.Session!));
        Assert.Null(shell.RunOne(_shell.Session!));

        Assert.Equal("[1] echo from the job\n[1] finished with 0: echo from the job\nfrom the job\n", _shell.Output);
    }

    private InteractiveShell Create() =>
        new(_shell.Interpreter, _shell.Registry, _shell.System.Files, _shell.Terminal, _screen, _screen.Write);
}
