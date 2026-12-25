using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class BuiltInCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("root");

    [Fact]
    public void Help_All_DescribesEveryRegisteredCommand()
    {
        int exitCode = Execute("help all");

        Assert.Equal(ExitCode.Success, exitCode);
        Assert.All(_shell.Registry.Commands, command =>
        {
            Assert.Contains(command.Name, _shell.Output, StringComparison.Ordinal);
            Assert.Contains(command.Summary, _shell.Output, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Help_WithCommandName_ShowsItsUsage()
    {
        Execute("help echo");

        Assert.Contains("Usage: echo [-n without a line end] [text...]", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_WithUnknownName_Fails()
    {
        int exitCode = Execute("help nothing");

        Assert.Equal(ExitCode.Failure, exitCode);
        Assert.Contains("nothing", _shell.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("hlep", "help")]
    [InlineData("grpe", "grep")]
    [InlineData("whomai", "whoami")]
    public void Execute_MistypedCommand_SuggestsTheRightOne(string typed, string expected)
    {
        Execute(typed);

        Assert.Contains($"'{expected}'", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Echo_WithQuotedText_KeepsInnerSpaces()
    {
        Execute("echo \"two  spaces\" end");

        Assert.Equal("two  spaces end" + "\n", _shell.Output);
    }

    [Fact]
    public void About_WhenRun_ShowsNameAndVersion()
    {
        Execute("about");

        Assert.Contains($"{ProductInfo.Name} {ProductInfo.Version}", _shell.Output, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _shell.Dispose();
    }

    private int Execute(string line) => _shell.Execute(line);
}
