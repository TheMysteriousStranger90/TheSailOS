using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Shell;

public sealed class LoginFlowTests : IDisposable
{
    private readonly ShellHarness _shell = new();

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Run_RightPassword_StartsASessionAtHome()
    {
        ShellSession? session = _shell.RunLogin("anna", TemporarySystem.AnnaPassword);

        Assert.Equal("anna", session?.UserName);
        Assert.Equal("/Home/anna", session?.CurrentDirectory.Value);
        Assert.Equal("~", session?.DisplayDirectory);
        Assert.DoesNotContain(TemporarySystem.AnnaPassword, _shell.Seen, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WrongPassword_StartsNoSession()
    {
        Assert.Null(_shell.RunLogin("anna", "wrong password"));
        Assert.Contains("Wrong name or password", _shell.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TemporarySystem.AnnaPassword)] // the same one again
    [InlineData("short")]
    [InlineData("a good new one", "a good new typo")]
    public void Run_PasswordMustChangeButIsNot_StartsNoSession(params string[] attempt)
    {
        _shell.System.Users.SetPassword("anna", TemporarySystem.AnnaPassword, mustChange: true);

        ShellSession? session = _shell.RunLogin(["anna", TemporarySystem.AnnaPassword, .. attempt]);

        Assert.Null(session);
        Assert.True(_shell.System.Users.Get("anna").MustChangePassword);
    }

    [Fact]
    public void Run_PasswordMustChangeAndIs_StartsASession()
    {
        _shell.System.Users.SetPassword("anna", TemporarySystem.AnnaPassword, mustChange: true);

        Assert.NotNull(_shell.RunLogin("anna", TemporarySystem.AnnaPassword, "a good new one", "a good new one"));
        Assert.NotNull(_shell.RunLogin("anna", "a good new one"));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("thesail", "thesail")]
    public void Run_NewSystemWithoutAChoice_CreatesTheDefaultAccount(string name, string password)
    {
        using var empty = new ShellHarness(withUsers: false);

        ShellSession? session = empty.RunLogin(name, password);

        Assert.Equal("thesail", session?.UserName);
        Assert.True(session?.Identity.IsAdministrator);
        Assert.Contains("Change it with 'passwd'", empty.Output, StringComparison.Ordinal);
        Assert.True(empty.RunLogin("thesail", "thesail")?.HasDefaultPassword);
    }

    [Fact]
    public void Run_NewSystem_CreatesTheFirstAdministrator()
    {
        using var empty = new ShellHarness(withUsers: false);

        Assert.Null(empty.RunLogin("captain", "admin"));
        ShellSession? session = empty.RunLogin("captain", "over the horizon", "over the horizon");

        Assert.True(session?.Identity.IsAdministrator);
        Assert.False(empty.System.NeedsSetup);
        Assert.DoesNotContain("over the horizon", empty.Seen, StringComparison.Ordinal);
    }
}
