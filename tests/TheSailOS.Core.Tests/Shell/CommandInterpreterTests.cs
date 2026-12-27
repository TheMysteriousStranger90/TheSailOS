using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class CommandInterpreterTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness(withCoreCommands: false).LogInAs("root");

    [Fact]
    public void Execute_KnownCommand_PassesArgumentsAndReturnsItsExitCode()
    {
        IReadOnlyList<string>? received = null;
        _shell.Registry.Register(new StubCommand("copy", context =>
        {
            received = context.Arguments;
            return 7;
        }));

        int exitCode = Execute("copy \"my file\" target");

        Assert.Equal(7, exitCode);
        Assert.Equal(["my file", "target"], received);
    }

    [Fact]
    public void Execute_EmptyLine_DoesNothing()
    {
        int exitCode = Execute("   ");

        Assert.Equal(ExitCode.Success, exitCode);
        Assert.Empty(_shell.Output);
        Assert.Empty(_shell.Error);
    }

    [Fact]
    public void Execute_UnknownCommand_SuggestsTheClosestOne()
    {
        _shell.Registry.Register(new StubCommand("help"));

        int exitCode = Execute("hlep");

        Assert.Equal(ExitCode.CommandNotFound, exitCode);
        Assert.Contains("hlep", _shell.Error, StringComparison.Ordinal);
        Assert.Contains("help", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_UnfinishedQuote_ReportsUsageErrorWithoutRunningTheCommand()
    {
        bool ran = false;
        _shell.Registry.Register(new StubCommand("echo", _ =>
        {
            ran = true;
            return ExitCode.Success;
        }));

        int exitCode = Execute("echo \"open");

        Assert.Equal(ExitCode.InvalidUsage, exitCode);
        Assert.False(ran);
        Assert.NotEmpty(_shell.Error);
    }

    [Fact]
    public void Execute_InvalidUsage_PrintsHowToUseTheCommand()
    {
        _shell.Registry.Register(new StubCommand("read", _ => ExitCode.InvalidUsage));

        Execute("read");

        Assert.Contains("Usage: read <value>", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_CommandThrows_ReportsTheErrorAndSurvives()
    {
        _shell.Registry.Register(new StubCommand("crash", _ => throw new InvalidOperationException("disk is on fire")));

        int exitCode = Execute("crash");

        Assert.Equal(ExitCode.Failure, exitCode);
        Assert.Contains("crash: disk is on fire", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_AdministratorCommandByAnotherUser_IsDeniedWithoutRunning()
    {
        bool ran = false;
        _shell.Registry.Register(new StubCommand("format", _ =>
        {
            ran = true;
            return ExitCode.Success;
        })
        { RequiresAdministrator = true });
        _shell.LogInAs("anna");

        Assert.Equal(ExitCode.Denied, Execute("format"));
        Assert.False(ran);
    }

    [Theory]
    [InlineData("anna", false, ExitCode.Success)]
    [InlineData("anna", true, ExitCode.Denied)]
    [InlineData("root", true, ExitCode.Success)]
    public void Execute_CommandThatTurnsTheMachineOff_NeedsAnAdministratorFromSomewhereElse(string user, bool isAway, int expected)
    {
        _shell.Registry.Register(new StubCommand("shutdown") { RequiresPresence = true });
        var session = new ShellSession(_shell.System.Users, user) { IsAway = isAway };

        Assert.Equal(expected, _shell.Interpreter.Execute("shutdown", _shell.Terminal, session));
        Assert.Equal(expected, _shell.Interpreter.Execute("sleep 0 | shutdown", _shell.Terminal, session));
    }

    public void Dispose()
    {
        _shell.Dispose();
    }

    private int Execute(string line) => _shell.Execute(line);
}
