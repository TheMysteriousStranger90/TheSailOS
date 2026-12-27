using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Tests.Shell;

public sealed class CommandRegistryTests
{
    [Fact]
    public void TryGet_DifferentCase_FindsTheCommand()
    {
        var registry = new CommandRegistry();
        var command = new StubCommand("help");
        registry.Register(command);

        bool found = registry.TryGet("HELP", out IShellCommand? result);

        Assert.True(found);
        Assert.Same(command, result);
    }

    [Fact]
    public void Register_NameAlreadyTaken_Throws()
    {
        var registry = new CommandRegistry();
        registry.Register(new StubCommand("help"));

        Assert.Throws<ArgumentException>(() => registry.Register(new StubCommand("Help")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    public void Register_InvalidName_Throws(string name)
    {
        var registry = new CommandRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register(new StubCommand(name)));
    }

    [Fact]
    public void Commands_AfterRegistration_AreSortedByName()
    {
        var registry = new CommandRegistry();
        registry.Register(new StubCommand("shutdown"));
        registry.Register(new StubCommand("about"));
        registry.Register(new StubCommand("help"));

        Assert.Equal(["about", "help", "shutdown"], registry.Commands.Select(command => command.Name));
    }

    [Theory]
    [InlineData("hlep", "help")]
    [InlineData("shutdwn", "shutdown")]
    [InlineData("ABOUT1", "about")]
    [InlineData("xyzzy", null)]
    [InlineData("a", null)]
    public void FindSimilar_MistypedName_SuggestsTheClosestCommand(string typed, string? expected)
    {
        var registry = new CommandRegistry();
        registry.Register(new StubCommand("help"));
        registry.Register(new StubCommand("shutdown"));
        registry.Register(new StubCommand("about"));

        Assert.Equal(expected, registry.FindSimilar(typed));
    }
}
