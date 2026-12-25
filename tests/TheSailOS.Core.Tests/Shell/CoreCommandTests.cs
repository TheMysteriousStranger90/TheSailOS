using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Shell;

public sealed class CoreCommandTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void FileCommands_EverydayWork_Succeeds()
    {
        Succeeds("mkdir trips");
        Succeeds("write trips/plan.txt \"two  spaces\" end");
        Succeeds("cd trips");
        Succeeds("copy plan.txt ~/copy.txt");
        Succeeds("move plan.txt route.txt");
        Succeeds("read ../copy.txt");
        Assert.Equal("two  spaces end" + Environment.NewLine, _shell.Output);
        Succeeds("ls");
        Assert.Contains("route.txt", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("plan.txt", _shell.Output, StringComparison.Ordinal);
        Succeeds("cd ..");
        Succeeds("pwd");
        Assert.Equal("/Home/anna" + Environment.NewLine, _shell.Output);
        Succeeds("delete trips", "yes");
        Assert.Equal(ExitCode.Failure, _shell.Execute("read trips/route.txt"));
    }

    [Theory]
    [InlineData("read /System/users.db")]
    [InlineData("read ../../System/users.db")]
    [InlineData("copy /system/USERS.DB ~/users.txt")]
    [InlineData("ls /System")]
    [InlineData("cd /System")]
    [InlineData("ls /Home/root")]
    [InlineData("move /Home/root ~/root")]
    [InlineData("write /Home/root/x.txt hello")]
    [InlineData("mkdir /mine")]
    [InlineData("delete /Home/root")]
    [InlineData("setpermissions /Home/root 777")]
    [InlineData("listusers")]
    [InlineData("createuser mallory")]
    [InlineData("deleteuser root")]
    [InlineData("useradmin grant anna")]
    [InlineData("settings login.max-failures 20")]
    [InlineData("log")]
    public void AnyCommand_BeyondTheRightsOfAUser_IsDenied(string line)
    {
        Assert.Equal(ExitCode.Denied, _shell.Execute(line));
    }

    [Fact]
    public void Delete_DirectoryWithoutConfirmation_KeepsIt()
    {
        Succeeds("mkdir box");

        Assert.Equal(ExitCode.Failure, _shell.Execute("delete box", "no"));
        Succeeds("cd box");
    }

    [Fact]
    public void ChangePassword_AsksForTheCurrentOneAndShowsNone()
    {
        Assert.Equal(ExitCode.Denied, _shell.Execute("changepassword", "wrong password"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("changepassword secret"));
        Assert.Equal(ExitCode.Success, _shell.Execute("changepassword", TemporarySystem.AnnaPassword, "a good new one", "a good new one"));

        Assert.DoesNotContain("good new one", _shell.Screen, StringComparison.Ordinal);
        Assert.NotNull(_shell.RunLogin("anna", "a good new one"));
    }

    [Fact]
    public void ChangeUserName_ContinuesTheSessionUnderTheNewName()
    {
        Succeeds("write note.txt hi");
        Succeeds("changeusername annabel");

        Assert.Equal("annabel", _shell.Session?.UserName);
        Succeeds("read note.txt");
    }

    [Fact]
    public void Logout_EndsTheSession()
    {
        Succeeds("logout");

        Assert.False(_shell.Session?.IsActive);
    }

    [Fact]
    public void Administrator_ManagesAnAccountFromStartToEnd()
    {
        _shell.LogInAs("root");
        Succeeds("createuser boris", "first password");
        Assert.True(_shell.System.Users.Get("boris").MustChangePassword);
        Succeeds("useradmin join boris crew");
        Succeeds("useradmin grant boris");
        Assert.True(_shell.System.Users.Get("boris").Identity.IsAdministrator);
        Succeeds("useradmin revoke boris");
        Succeeds("useradmin disable boris");
        Succeeds("listusers");
        Assert.Contains("disabled", _shell.Output, StringComparison.Ordinal);
        Succeeds("deleteuser boris", "yes");
        Assert.Null(_shell.System.Users.Find("boris"));
        Succeeds("log 50");
        Assert.Contains("User boris deleted", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("first password", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.Execute("deleteuser root"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("useradmin revoke root"));
    }

    [Fact]
    public void Session_AccountDisabledMeanwhile_IsNoLongerActive()
    {
        _shell.System.Users.SetDisabled("anna", isDisabled: true);

        Assert.False(_shell.Session?.IsActive);
    }

    [Fact]
    public void Help_ForAUser_HidesAdministratorCommands()
    {
        Succeeds("help");

        Assert.Contains("whoami", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("deleteuser", _shell.Output, StringComparison.Ordinal);
    }

    private void Succeeds(string line, params string[] answers)
    {
        int exitCode = _shell.Execute(line, answers);
        Assert.True(exitCode == ExitCode.Success, $"'{line}' returned {exitCode}: {_shell.Error}");
    }
}
