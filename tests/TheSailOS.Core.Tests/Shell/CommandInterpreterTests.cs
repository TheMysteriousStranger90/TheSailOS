using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class CommandInterpreterTests : IDisposable
{
    private readonly CommandRegistry _registry = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    [Fact]
    public void Execute_KnownCommand_PassesArgumentsAndReturnsItsExitCode()
    {
        IReadOnlyList<string>? received = null;
        _registry.Register(new StubCommand("copy", context =>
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
        Assert.Empty(_output.ToString());
        Assert.Empty(_error.ToString());
    }

    [Fact]
    public void Execute_UnknownCommand_SuggestsTheClosestOne()
    {
        _registry.Register(new StubCommand("help"));

        int exitCode = Execute("hlep");

        Assert.Equal(ExitCode.CommandNotFound, exitCode);
        Assert.Contains("hlep", _error.ToString(), StringComparison.Ordinal);
        Assert.Contains("help", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_UnfinishedQuote_ReportsUsageErrorWithoutRunningTheCommand()
    {
        bool ran = false;
        _registry.Register(new StubCommand("echo", _ =>
        {
            ran = true;
            return ExitCode.Success;
        }));

        int exitCode = Execute("echo \"open");

        Assert.Equal(ExitCode.InvalidUsage, exitCode);
        Assert.False(ran);
        Assert.NotEmpty(_error.ToString());
    }

    [Fact]
    public void Execute_InvalidUsage_PrintsHowToUseTheCommand()
    {
        _registry.Register(new StubCommand("read", _ => ExitCode.InvalidUsage));

        Execute("read");

        Assert.Contains("Usage: read <value>", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_CommandThrows_ReportsTheErrorAndSurvives()
    {
        _registry.Register(new StubCommand("crash", _ => throw new InvalidOperationException("disk is on fire")));

        int exitCode = Execute("crash");

        Assert.Equal(ExitCode.Failure, exitCode);
        Assert.Contains("crash: disk is on fire", _error.ToString(), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
    }

    private int Execute(string line) => new CommandInterpreter(_registry).Execute(line, _output, _error);
}
