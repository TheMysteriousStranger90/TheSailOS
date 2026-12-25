using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Users;

public sealed class AuthenticatorTests : IDisposable
{
    private readonly TemporarySystem _volume = new();

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Login_RightPassword_IgnoresTheCaseOfTheName()
    {
        LoginResult result = Login("ANNA", TemporarySystem.AnnaPassword);

        Assert.Equal(LoginStatus.Success, result.Status);
        Assert.Equal("anna", result.Account?.Name);
    }

    [Theory]
    [InlineData("anna", "wrong password")]
    [InlineData("nobody", "battery staple")]
    [InlineData("anna", "")]
    public void Login_WrongNameOrPassword_GivesTheSameAnswer(string name, string password)
    {
        LoginResult result = Login(name, password);

        Assert.Equal(new LoginResult(LoginStatus.Rejected), result);
    }

    [Theory]
    [InlineData("anna")]
    [InlineData("nobody")]
    public void Login_FiveWrongPasswords_LocksForLongerEachTime(string name)
    {
        Assert.Equal(TimeSpan.FromMinutes(1), FailUntilLocked(name));
        Assert.Equal(LoginStatus.Locked, Login(name, TemporarySystem.AnnaPassword).Status);

        _volume.Clock.Advance(TimeSpan.FromMinutes(1.1));

        Assert.Equal(TimeSpan.FromMinutes(2), FailUntilLocked(name));
    }

    [Fact]
    public void Login_LockedAccount_StaysLockedAfterARestart()
    {
        FailUntilLocked("anna");

        _volume.Reopen();

        Assert.Equal(LoginStatus.Locked, Login("anna", TemporarySystem.AnnaPassword).Status);
        _volume.Clock.Advance(TimeSpan.FromMinutes(1.1));
        Assert.Equal(LoginStatus.Success, Login("anna", TemporarySystem.AnnaPassword).Status);
        Assert.Equal(0, _volume.System.Users.Get("anna").Failures);
    }

    [Fact]
    public void Login_DisabledAccount_IsRejected()
    {
        _volume.System.Users.SetDisabled("anna", isDisabled: true);

        Assert.Equal(LoginStatus.Rejected, Login("anna", TemporarySystem.AnnaPassword).Status);
    }

    [Fact]
    public void Login_ExpiredPassword_RequiresANewOne()
    {
        _volume.System.Settings.Set("password.max-age-days", 90);
        _volume.Clock.Advance(TimeSpan.FromDays(91));

        Assert.Equal(LoginStatus.PasswordChangeRequired, Login("anna", TemporarySystem.AnnaPassword).Status);
        Assert.Equal(LoginStatus.PasswordChangeRequired, Login("anna", TemporarySystem.AnnaPassword).Status);

        _volume.System.Users.SetPassword("anna", "a brand new one");
        Assert.Equal(LoginStatus.Success, Login("anna", "a brand new one").Status);
    }

    /// <summary>The locked file stands for a full disk: nothing can be written.</summary>
    [Fact]
    public void Login_DatabaseCannotBeWritten_StillLocksAndStillLetsTheRightOneIn()
    {
        Login("root", "wrong password");
        using (File.Open(_volume.Directory + "/System/journal.tmp", FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.Equal(LoginStatus.Success, Login("root", TemporarySystem.AdminPassword).Status);
            Assert.Equal(TimeSpan.FromMinutes(1), FailUntilLocked("anna"));
        }
    }

    [Fact]
    public void Login_AnyOutcome_LeavesNoPasswordOnTheDisk()
    {
        Login("anna", TemporarySystem.AnnaPassword);
        Login("anna", "my secret mistake");
        Login("my secret mistake", "x");

        foreach (string file in Directory.EnumerateFiles(_volume.Directory, "*", SearchOption.AllDirectories))
        {
            string contents = File.ReadAllText(file);
            Assert.DoesNotContain(TemporarySystem.AnnaPassword, contents, StringComparison.Ordinal);
            Assert.DoesNotContain("my secret mistake", contents, StringComparison.Ordinal);
        }
    }

    private LoginResult Login(string name, string password) => _volume.System.Authenticator.Login(name, password);

    private TimeSpan FailUntilLocked(string name)
    {
        for (int attempt = 1; attempt < 5; attempt++)
        {
            Assert.Equal(LoginStatus.Rejected, Login(name, "wrong password").Status);
        }

        LoginResult last = Login(name, "wrong password");
        Assert.Equal(LoginStatus.Locked, last.Status);
        return last.LockedFor;
    }
}
