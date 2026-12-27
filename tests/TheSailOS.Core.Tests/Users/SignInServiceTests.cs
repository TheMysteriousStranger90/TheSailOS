using TheSailOS.Core.Shell;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Users;

public sealed class SignInServiceTests : IDisposable
{
    private const string NewPassword = "another long one";
    private readonly TemporarySystem _volume = new();

    private SignInService Service => new(_volume.System);

    [Fact]
    public void SignIn_RightPassword_StartsASession()
    {
        (ShellSession? session, LoginResult result) = Service.SignIn("anna", TemporarySystem.AnnaPassword);

        Assert.Equal(LoginStatus.Success, result.Status);
        Assert.Equal("anna", session?.UserName);
    }

    [Fact]
    public void SignIn_WrongPassword_StartsNone()
    {
        (ShellSession? session, LoginResult result) = Service.SignIn("anna", "wrong");

        Assert.Equal(LoginStatus.Rejected, result.Status);
        Assert.Null(session);
    }

    [Fact]
    public void ChangePassword_Required_StartsTheSessionOnlyWithAGoodOne()
    {
        _volume.System.Users.SetPassword("anna", TemporarySystem.AnnaPassword, mustChange: true);
        (ShellSession? session, LoginResult result) = Service.SignIn("anna", TemporarySystem.AnnaPassword);
        Assert.Null(session);
        UserAccount account = result.Account!;

        Assert.Equal((null, AccountProblem.PasswordUnchanged), Service.ChangePassword(account, TemporarySystem.AnnaPassword, TemporarySystem.AnnaPassword));
        Assert.Equal((null, AccountProblem.PasswordTooShort), Service.ChangePassword(account, "short", "short"));
        Assert.Equal((null, AccountProblem.PasswordsDiffer), Service.ChangePassword(account, NewPassword, NewPassword + "x"));
        (session, AccountProblem? problem) = Service.ChangePassword(account, NewPassword, NewPassword);

        Assert.Null(problem);
        Assert.Equal("anna", session?.UserName);
        Assert.Equal(LoginStatus.Success, Service.SignIn("anna", NewPassword).Result.Status);
    }

    [Fact]
    public void CreateFirstUser_OnAnEmptySystem_MakesAnAdministrator()
    {
        using var volume = new TemporarySystem(withUsers: false);
        var service = new SignInService(volume.System);
        Assert.True(service.NeedsFirstUser);

        Assert.Equal((null, AccountProblem.NameLength), service.CreateFirstUser("x", NewPassword, NewPassword));
        Assert.Equal((null, AccountProblem.PasswordsDiffer), service.CreateFirstUser("captain", NewPassword, ""));
        (ShellSession? session, _) = service.CreateFirstUser("captain", NewPassword, NewPassword);

        Assert.True(session?.Identity.IsAdministrator);
        Assert.False(service.NeedsFirstUser);
    }

    [Fact]
    public void CreateFirstUser_NothingTyped_MakesTheDefaultAccount()
    {
        using var volume = new TemporarySystem(withUsers: false);
        var service = new SignInService(volume.System);

        // The default password belongs to the default name only.
        Assert.Equal((null, AccountProblem.PasswordTooShort), service.CreateFirstUser("captain", "", ""));
        Assert.Equal((null, AccountProblem.PasswordTooShort), service.CreateFirstUser("captain", "thesail", "thesail"));
        Assert.Equal((null, AccountProblem.PasswordsDiffer), service.CreateFirstUser("", NewPassword, ""));
        (ShellSession? session, _) = service.CreateFirstUser("", "", "");

        Assert.Equal("thesail", session?.UserName);
        Assert.True(session?.HasDefaultPassword);
        Assert.True(service.SignIn("thesail", "thesail").Session?.HasDefaultPassword);

        volume.System.Users.SetPassword("thesail", NewPassword);
        Assert.False(service.SignIn("thesail", NewPassword).Session?.HasDefaultPassword);
    }

    [Fact]
    public void StartLiveSession_OnAnInstalledSystem_IsRefused() =>
        Assert.Throws<InvalidOperationException>(Service.StartLiveSession);

    [Fact]
    public void Approve_OnlyAnAdministrator_IsAccepted()
    {
        ShellSession session = Service.SignIn("anna", TemporarySystem.AnnaPassword).Session!;

        Assert.Equal(LoginStatus.Rejected, Service.Approve(session, "anna", TemporarySystem.AnnaPassword, "Stop the network").Status);
        Assert.Equal(LoginStatus.Rejected, Service.Approve(session, "root", "wrong", "Stop the network").Status);
        Assert.Equal(LoginStatus.Success, Service.Approve(session, "root", TemporarySystem.AdminPassword, "Stop the network").Status);
        Assert.Contains(_volume.System.Log.ReadLast(5), line => line.Contains("Allowed anna: Stop the network", StringComparison.Ordinal));
        Assert.False(session.Identity.IsAdministrator);
    }

    [Fact]
    public void Unlock_NeedsThePasswordOfThisUser()
    {
        ShellSession session = Service.SignIn("anna", TemporarySystem.AnnaPassword).Session!;

        Assert.Equal(LoginStatus.Rejected, Service.Unlock(session, TemporarySystem.AdminPassword).Status);
        Assert.Equal(LoginStatus.Success, Service.Unlock(session, TemporarySystem.AnnaPassword).Status);
    }

    public void Dispose() => _volume.Dispose();
}
