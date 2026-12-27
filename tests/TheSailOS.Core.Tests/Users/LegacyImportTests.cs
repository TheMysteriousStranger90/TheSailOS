using System.Security.Cryptography;
using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Users;

public sealed class LegacyImportTests : IDisposable
{
    private readonly TemporarySystem _volume = new(withUsers: false);

    public LegacyImportTests()
    {
        _volume.WriteFile("/System/Users/usersthesail.dat", string.Join("\r\n",
            $"admin:{OldHash("admin")}:Administrator:True:0",
            $"Anna:{OldHash("anna1234")}:Standard:False:638700000000000000",
            "broken line",
            $"x:{OldHash("tooshortname")}:Standard:False:0",
            "forged:nothash:Administrator:False:0"));
        _volume.WriteFile("/Home/Anna/diary.txt", "dear diary");
        _volume.WriteFile("/Home/Anna/notes.txt", "notes");
        _volume.WriteFile("/System/permissions.dat", string.Join("\r\n",
            @"0:\Home\Anna\diary.txt|Anna|True|False",
            @"0:\System\Users\usersthesail.dat|Anna|True|True",
            @"0:\..\System\users.db|Anna|True|True"));
        _volume.Reopen();
    }

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Open_OldVolume_ImportsValidAccountsOnly()
    {
        UserDirectory users = _volume.System.Users;

        Assert.False(_volume.System.NeedsSetup);
        Assert.Equal(["admin", "Anna"], users.Accounts.Select(account => account.Name));
        Assert.True(users.Get("admin").Identity.IsAdministrator);
        Assert.False(users.Get("anna").Identity.IsAdministrator);
    }

    [Fact]
    public void Login_WithTheOldPassword_ReplacesTheHashAndAsksForANewPassword()
    {
        LoginResult result = _volume.System.Authenticator.Login("admin", "admin");

        Assert.Equal(LoginStatus.PasswordChangeRequired, result.Status);
        string database = _volume.ReadFile("/System/users.db");
        Assert.DoesNotContain(OldHash("admin"), database, StringComparison.Ordinal);
        Assert.Contains("$argon2id$", database, StringComparison.Ordinal);
    }

    [Fact]
    public void Permissions_AreTakenOverForUserFilesOnly()
    {
        SailSystem system = _volume.System;
        Identity anna = system.Users.Get("anna").Identity;

        Assert.Equal("r--------", system.Files.GetEntry(anna, SailPath.Parse("/Home/Anna/diary.txt")).Ownership.Permissions.ToString());
        Assert.Equal("notes"u8, system.Files.ReadAllBytes(anna, SailPath.Parse("/Home/Anna/notes.txt")));
        Assert.Throws<UnauthorizedAccessException>(() => system.Files.ReadAllBytes(anna, SailPath.Parse("/System/users.db")));
        Assert.Throws<UnauthorizedAccessException>(() => system.Files.ReadAllBytes(anna, SailPath.Parse("/System/Imported/usersthesail.dat")));
    }

    [Fact]
    public void Open_SecondTime_DoesNotImportAgain()
    {
        _volume.System.Users.Delete("anna", "admin");

        _volume.Reopen();

        Assert.Equal(["admin"], _volume.System.Users.Accounts.Select(account => account.Name));
        Assert.True(File.Exists(_volume.Directory + "/System/Imported/usersthesail.dat"));
    }

    private static string OldHash(string password) => Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(password)));
}
