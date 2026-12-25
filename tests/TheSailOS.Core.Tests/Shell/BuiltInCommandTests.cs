using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class BuiltInCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("root");

    [Fact]
    public void Help_WithoutArguments_ListsEveryRegisteredCommand()
    {
        int exitCode = Execute("help");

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

        Assert.Contains("Usage: echo [text...]", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Help_WithUnknownName_Fails()
    {
        int exitCode = Execute("help nothing");

        Assert.Equal(ExitCode.Failure, exitCode);
        Assert.Contains("nothing", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Echo_WithQuotedText_KeepsInnerSpaces()
    {
        Execute("echo \"two  spaces\" end");

        Assert.Equal("two  spaces end" + Environment.NewLine, _shell.Output);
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
