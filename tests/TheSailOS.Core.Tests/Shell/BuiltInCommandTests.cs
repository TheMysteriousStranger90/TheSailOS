using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Commands;

namespace TheSailOS.Core.Tests.Shell;

public sealed class BuiltInCommandTests : IDisposable
{
    private readonly CommandRegistry _registry = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public BuiltInCommandTests()
    {
        _registry.Register(new HelpCommand(_registry));
        _registry.Register(new EchoCommand());
        _registry.Register(new AboutCommand());
    }

    [Fact]
    public void Help_WithoutArguments_ListsEveryRegisteredCommand()
    {
        int exitCode = Execute("help");

        Assert.Equal(ExitCode.Success, exitCode);
        Assert.All(_registry.Commands, command =>
        {
            Assert.Contains(command.Name, _output.ToString(), StringComparison.Ordinal);
            Assert.Contains(command.Summary, _output.ToString(), StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Help_WithCommandName_ShowsItsUsage()
    {
        Execute("help echo");

        Assert.Contains("Usage: echo [text...]", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Help_WithUnknownName_Fails()
    {
        int exitCode = Execute("help nothing");

        Assert.Equal(ExitCode.Failure, exitCode);
        Assert.Contains("nothing", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Echo_WithQuotedText_KeepsInnerSpaces()
    {
        Execute("echo \"two  spaces\" end");

        Assert.Equal("two  spaces end" + Environment.NewLine, _output.ToString());
    }

    [Fact]
    public void About_WhenRun_ShowsNameAndVersion()
    {
        Execute("about");

        Assert.Contains($"{ProductInfo.Name} {ProductInfo.Version}", _output.ToString(), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
    }

    private int Execute(string line) => new CommandInterpreter(_registry).Execute(line, _output, _error);
}
