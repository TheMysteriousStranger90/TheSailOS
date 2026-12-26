using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Storage;

/// <summary>A volume in a temporary directory with the system layout and three users.</summary>
internal sealed class TemporaryVolume : IDisposable
{
    public static readonly Identity Admin = new("root", [Identity.AdministratorsGroup, Identity.UsersGroup]);
    public static readonly Identity Anna = new("anna", [Identity.UsersGroup, "crew"]);
    public static readonly Identity Boris = new("boris", [Identity.UsersGroup]);

    public TemporaryVolume()
    {
        Directory = System.IO.Directory.CreateTempSubdirectory("sail-tests-").FullName;
        Store = new DiskStore(Directory);
        Store.CreateDirectory(Path("/System"));
        Store.CreateDirectory(Path("/Home"));
        Catalog = new PermissionCatalog(Store);
        Files = new FileService(Store, Catalog);

        foreach (Identity user in new[] { Anna, Boris })
        {
            Files.CreateDirectory(Admin, Path($"/Home/{user.Name}"));
            Files.SetOwnership(Admin, Path($"/Home/{user.Name}"), PermissionSet.Parse("700"), user.Name, Identity.UsersGroup);
        }
    }

    public string Directory { get; }

    public DiskStore Store { get; }

    public PermissionCatalog Catalog { get; }

    public FileService Files { get; }

    public static SailPath Path(string text) => SailPath.Parse(text);

    public void Dispose() => TestFolder.Delete(Directory);
}
