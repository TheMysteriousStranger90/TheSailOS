using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using static TheSailOS.Core.Tests.Storage.TemporaryVolume;

namespace TheSailOS.Core.Tests.Storage;

public sealed class FileServiceTests : IDisposable
{
    private readonly TemporaryVolume _volume = new();

    private FileService Files => _volume.Files;

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Copy_BinaryFile_KeepsEveryByte()
    {
        byte[] contents = [.. Enumerable.Range(0, 200_000).Select(i => (byte)(i * 31))];
        Files.WriteAllBytes(Anna, Path("/Home/anna/picture.bin"), contents);

        Files.Copy(Anna, Path("/Home/anna/picture.bin"), Path("/Home/anna/copy.bin"));

        Assert.Equal(contents, Files.ReadAllBytes(Anna, Path("/Home/anna/copy.bin")));
    }

    [Theory]
    [InlineData("/Home/anna/secret.txt")]
    [InlineData("/home/ANNA/SECRET.TXT")]
    [InlineData("/Home/boris/../anna/secret.txt")]
    [InlineData("/System/permissions.db")]
    public void AnyOperation_OnSomeoneElsesFile_IsDenied(string path)
    {
        Files.WriteAllBytes(Anna, Path("/Home/anna/secret.txt"), "secret"u8);
        SailPath target = Path(path);
        SailPath own = Path("/Home/boris/stolen.txt");

        Assert.Throws<UnauthorizedAccessException>(() => Files.ReadAllBytes(Boris, target));
        Assert.Throws<UnauthorizedAccessException>(() => Files.WriteAllBytes(Boris, target, "mine"u8));
        Assert.Throws<UnauthorizedAccessException>(() => Files.Copy(Boris, target, own));
        Assert.Throws<UnauthorizedAccessException>(() => Files.Move(Boris, target, own));
        Assert.Throws<UnauthorizedAccessException>(() => Files.Delete(Boris, target));
        Assert.Throws<UnauthorizedAccessException>(() => Files.List(Boris, target.Parent));
        Assert.Throws<UnauthorizedAccessException>(() => Files.GetEntry(Boris, target));
        Assert.Throws<UnauthorizedAccessException>(() => Files.SetOwnership(Boris, target, PermissionSet.Parse("777")));
        Assert.Throws<UnauthorizedAccessException>(() => Files.Enter(Boris, target.Parent));
        Assert.Equal("secret"u8, Files.ReadAllBytes(Anna, Path("/Home/anna/secret.txt")));
    }

    [Fact]
    public void AnyOperation_ThroughAShortName_IsDenied()
    {
        var store = new StoreWithShortNames(_volume.Directory);
        var files = new FileService(store, new PermissionCatalog(store));

        Assert.Throws<UnauthorizedAccessException>(() => files.GetEntry(Boris, Path("/Home/ANNA~1")));
        Assert.Throws<UnauthorizedAccessException>(() => files.ReadAllBytes(Boris, Path("/Home/ANNA~1/secret.txt")));
        Assert.Throws<UnauthorizedAccessException>(() => files.CreateDirectory(Anna, Path("/Home/ANNA~1")));
    }

    [Fact]
    public void WriteAllBytes_FileWithoutARecordOfItsOwn_DoesNotChangeTheOwner()
    {
        Files.CreateDirectory(Admin, Path("/Shared"));
        Files.SetOwnership(Admin, Path("/Shared"), PermissionSet.Parse("777"));
        _volume.Store.WriteAllBytes(Path("/Shared/copied-from-outside.txt"), "x"u8);

        Files.WriteAllBytes(Boris, Path("/Shared/copied-from-outside.txt"), "y"u8);

        Assert.Equal("root", Files.GetEntry(Boris, Path("/Shared/copied-from-outside.txt")).Ownership.Owner);
    }

    [Fact]
    public void GroupPermissions_ApplyToMembersOnly()
    {
        Files.CreateDirectory(Admin, Path("/Crew"));
        Files.SetOwnership(Admin, Path("/Crew"), PermissionSet.Parse("770"), group: "crew");

        Files.WriteAllBytes(Anna, Path("/Crew/log.txt"), "day 1"u8);

        Assert.Equal("anna", Files.GetEntry(Anna, Path("/Crew/log.txt")).Ownership.Owner);
        Assert.Equal("rw-rw----", Files.GetEntry(Anna, Path("/Crew/log.txt")).Ownership.Permissions.ToString());
        Assert.Throws<UnauthorizedAccessException>(() => Files.ReadAllBytes(Boris, Path("/Crew/log.txt")));
    }

    [Fact]
    public void SetOwnership_ByTheOwner_ChangesPermissionsButNotTheOwner()
    {
        SailPath file = Path("/Home/anna/notes.txt");
        Files.WriteAllBytes(Anna, file, "x"u8);

        Files.SetOwnership(Anna, file, PermissionSet.Parse("rw-r--r--"));

        Assert.Equal("rw-r--r--", Files.GetEntry(Anna, file).Ownership.Permissions.ToString());
        Assert.Throws<UnauthorizedAccessException>(() => Files.SetOwnership(Anna, file, owner: "boris"));
    }

    [Fact]
    public void Delete_ThenCreateAgainByAnother_DoesNotRestoreTheOldOwner()
    {
        Files.CreateDirectory(Admin, Path("/Shared"));
        Files.SetOwnership(Admin, Path("/Shared"), PermissionSet.Parse("777"));
        Files.WriteAllBytes(Anna, Path("/Shared/a.txt"), "x"u8);
        Files.Delete(Anna, Path("/Shared/a.txt"));

        Files.WriteAllBytes(Boris, Path("/Shared/a.txt"), "y"u8);

        Assert.Equal("boris", Files.GetEntry(Boris, Path("/Shared/a.txt")).Ownership.Owner);
    }

    [Fact]
    public void Delete_DirectoryWithAForeignSubdirectory_DeletesNothing()
    {
        Files.CreateDirectory(Anna, Path("/Home/anna/box"));
        Files.WriteAllBytes(Anna, Path("/Home/anna/box/a.txt"), "x"u8);
        Files.CreateDirectory(Admin, Path("/Home/anna/box/admin"));
        Files.SetOwnership(Admin, Path("/Home/anna/box/admin"), PermissionSet.Parse("700"));

        Assert.Throws<UnauthorizedAccessException>(() => Files.Delete(Anna, Path("/Home/anna/box")));

        Assert.Equal("x"u8, Files.ReadAllBytes(Anna, Path("/Home/anna/box/a.txt")));
    }

    [Fact]
    public void Move_ToAnotherDirectory_KeepsOwnerAndPermissions()
    {
        Files.CreateDirectory(Admin, Path("/Shared"));
        Files.SetOwnership(Admin, Path("/Shared"), PermissionSet.Parse("777"));
        Files.WriteAllBytes(Anna, Path("/Home/anna/private.txt"), "x"u8);

        Files.Move(Anna, Path("/Home/anna/private.txt"), Path("/Shared"));

        Assert.Throws<UnauthorizedAccessException>(() => Files.ReadAllBytes(Boris, Path("/Shared/private.txt")));
        Assert.Equal("anna", Files.GetEntry(Anna, Path("/Shared/private.txt")).Ownership.Owner);
    }

    [Theory]
    [InlineData("/System")]
    [InlineData("/Home")]
    [InlineData("/system/permissions.db")]
    public void SystemDirectories_CannotBeMovedOrDeletedEvenByAnAdministrator(string path)
    {
        _volume.Catalog.ReplaceOwner("nobody", "nobody");

        Assert.ThrowsAny<Exception>(() => Files.Delete(Admin, Path(path)));
        Assert.ThrowsAny<Exception>(() => Files.Move(Admin, Path(path), Path("/elsewhere")));
        Assert.True(_volume.Store.Exists(Path(path)));
    }

    [Fact]
    public void Copy_DirectoryIntoItself_IsRefused()
    {
        Files.CreateDirectory(Anna, Path("/Home/anna/box"));

        Assert.Throws<IOException>(() => Files.Copy(Anna, Path("/Home/anna/box"), Path("/Home/anna/box/inner")));
        Assert.Empty(Files.List(Anna, Path("/Home/anna/box")));
    }

    [Fact]
    public void Permissions_AfterReload_AreTheSame()
    {
        Files.WriteAllBytes(Anna, Path("/Home/anna/notes.txt"), "x"u8);
        Files.SetOwnership(Anna, Path("/Home/anna/notes.txt"), PermissionSet.Parse("640"));

        var reloaded = new PermissionCatalog(_volume.Store);

        Assert.Equal("rw-r-----", reloaded.Get(Path("/Home/anna/notes.txt"), isDirectory: false).Permissions.ToString());
        Assert.Equal("anna", reloaded.Get(Path("/Home/anna"), isDirectory: true).Owner);
    }

    [Fact]
    public void PermissionCatalog_DamagedFile_DoesNotLoadAsEmpty()
    {
        File.WriteAllText(System.IO.Path.Combine(_volume.Directory, "System", "permissions.db"), "TheSailOS permissions 1\n/Home/an");

        Assert.Throws<InvalidDataException>(() => new PermissionCatalog(_volume.Store));
    }

    /// <summary>Like FAT: a name nobody listed still opens a directory.</summary>
    private sealed class StoreWithShortNames(string root) : DiskStore(root)
    {
        public override bool Exists(SailPath path) =>
            path.Value.Contains('~', StringComparison.Ordinal) || base.Exists(path);
    }
}
