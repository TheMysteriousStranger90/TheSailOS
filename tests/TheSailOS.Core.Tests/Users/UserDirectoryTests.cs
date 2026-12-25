using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Users;

public sealed class UserDirectoryTests : IDisposable
{
    private readonly TemporarySystem _volume = new();

    private UserDirectory Users => _volume.System.Users;

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Create_NewUser_GetsAPrivateHomeAndSurvivesARestart()
    {
        Users.Create("boris", "long enough", isAdministrator: false);
        SailSystem reopened = _volume.Reopen();

        Assert.Equal(["anna", "boris", "root"], reopened.Users.Accounts.Select(account => account.Name));
        FileEntry home = reopened.Files.GetEntry(reopened.Users.Get("boris").Identity, SailPath.Parse("/Home/boris"));
        Assert.Equal(new Ownership("boris", "users", PermissionSet.Parse("700")), home.Ownership);
        Assert.Throws<UnauthorizedAccessException>(() =>
            reopened.Files.List(reopened.Users.Get("anna").Identity, SailPath.Parse("/Home/boris")));
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("1st")]
    [InlineData("a:b:c")]
    [InlineData("anna\tx")]
    [InlineData("../root")]
    [InlineData("System")]
    [InlineData("Anna")]
    [InlineData("a_name_that_is_much_too_long")]
    public void Create_BadOrTakenName_IsRefused(string name)
    {
        Assert.Throws<ArgumentException>(() => Users.Create(name, "long enough", isAdministrator: false));
    }

    [Theory]
    [InlineData("short")]
    [InlineData("password")]
    [InlineData("aaaaaaaaaa")]
    [InlineData("christopher")]
    public void Create_WeakPassword_IsRefused(string password)
    {
        Assert.Throws<ArgumentException>(() => Users.Create("christopher", password, isAdministrator: false));
        Assert.Null(Users.Find("christopher"));
    }

    [Fact]
    public void LastAdministrator_CannotBeRemovedInAnyWay()
    {
        Assert.Throws<ArgumentException>(() => Users.Delete("root", "anna"));
        Assert.Throws<ArgumentException>(() => Users.SetDisabled("root", isDisabled: true));
        Assert.Throws<ArgumentException>(() => Users.RemoveFromGroup("root", Identity.AdministratorsGroup));

        Users.AddToGroup("anna", Identity.AdministratorsGroup);
        Users.Delete("root", "anna");

        Assert.Equal(["anna"], Users.Accounts.Select(account => account.Name));
    }

    [Fact]
    public void Delete_ThenCreateWithTheSameName_DoesNotInheritAnything()
    {
        SailSystem system = _volume.System;
        Identity root = Users.Get("root").Identity;
        system.Files.CreateDirectory(root, SailPath.Parse("/Shared"));
        system.Files.SetOwnership(root, SailPath.Parse("/Shared"), PermissionSet.Parse("777"));
        system.Files.WriteAllBytes(Users.Get("anna").Identity, SailPath.Parse("/Shared/a.txt"), "x"u8);

        Users.Delete("anna", heir: "root");
        Users.Create("anna", "someone else", isAdministrator: false);

        Assert.Equal("root", system.Files.GetEntry(root, SailPath.Parse("/Shared/a.txt")).Ownership.Owner);
        Assert.Equal(["Documents", "Downloads"], system.Files.List(Users.Get("anna").Identity, SailPath.Parse("/Home/anna")).Select(entry => entry.Name));
    }

    [Fact]
    public void Rename_User_KeepsPasswordFilesAndRights()
    {
        SailSystem system = _volume.System;
        system.Files.WriteAllBytes(Users.Get("anna").Identity, SailPath.Parse("/Home/anna/a.txt"), "x"u8);

        Users.Rename("anna", "annabel");

        Assert.Null(Users.Find("anna"));
        Assert.Equal(LoginStatus.Success, system.Authenticator.Login("annabel", TemporarySystem.AnnaPassword).Status);
        Assert.Equal("x"u8, system.Files.ReadAllBytes(Users.Get("annabel").Identity, SailPath.Parse("/Home/annabel/a.txt")));
    }

    [Theory]
    [InlineData("TheSailOS users 1\nroot\t$argon2id")]
    [InlineData("")]
    [InlineData("TheSailOS users 1\nroot\tx\tusers\nend\n")]
    public void Open_DamagedDatabase_FailsInsteadOfOfferingTheSetup(string contents)
    {
        _volume.WriteFile("/System/users.db", contents);

        Assert.Throws<InvalidDataException>(() => _volume.Reopen());
    }
}
