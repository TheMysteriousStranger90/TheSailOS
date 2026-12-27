using System.Text;
using TheSailOS.Core.History;
using TheSailOS.Core.Security;
using TheSailOS.Core.Settings;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.History;

/// <summary>A volume with a time machine and the home directories of two users.</summary>
internal sealed class HistoryVolume : IDisposable
{
    public static readonly Identity Admin = new("root", [Identity.AdministratorsGroup, Identity.UsersGroup]);
    public static readonly Identity Anna = new("anna", [Identity.UsersGroup]);
    public static readonly Identity Boris = new("boris", [Identity.UsersGroup]);

    public HistoryVolume()
    {
        Directory = global::System.IO.Directory.CreateTempSubdirectory("sail-tests-").FullName;
        Reopen();
        Store.CreateDirectory(Path("/Home"));
        foreach (Identity user in new[] { Anna, Boris })
        {
            Store.CreateDirectory(Path($"/Home/{user.Name}"));
            Catalog.Set(Path($"/Home/{user.Name}"), new Ownership(user.Name, Identity.UsersGroup, PermissionSet.Parse("700")), isDirectory: true);
        }
    }

    public string Directory { get; }

    public FakeClock Clock { get; } = new();

    public FragileStore Store { get; private set; } = null!;

    public SystemSettings Settings { get; private set; } = null!;

    public PermissionCatalog Catalog { get; private set; } = null!;

    public FileHistory History { get; private set; } = null!;

    public FileService Files { get; private set; } = null!;

    public TimeMachine Machine { get; private set; } = null!;

    public static SailPath Path(string text) => SailPath.Parse(text);

    /// <summary>Starts the system again from what is on the disk.</summary>
    public void Reopen()
    {
        Store = new FragileStore(Directory);
        Store.CreateDirectory(Path("/System"));
        Store.Recover();
        Settings = new SystemSettings(Store);
        Catalog = new PermissionCatalog(Store);
        History = new FileHistory(Store, Settings, Clock);
        Settings.Changing += (user, name, old) => History.NoteSetting(user, name, old.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
        Files = new FileService(Store, Catalog, History);
        Machine = new TimeMachine(Store, Catalog, Files, History, Settings);
    }

    /// <summary>Writes as Anna. Each call is in another minute, so that none of them is left out.</summary>
    public int Write(string path, string text)
    {
        Files.WriteAllBytes(Anna, Path(path), Encoding.UTF8.GetBytes(text));
        return Next();
    }

    /// <summary>Lets some time go by.</summary>
    /// <returns>The number of the last step.</returns>
    public int Next()
    {
        Clock.Advance(TimeSpan.FromMinutes(2));
        return History.Steps is [.., var last] ? last.Id : 0;
    }

    /// <summary>The contents now, or <see langword="null"/> if the file does not exist.</summary>
    public string? Read(string path) => Store.FileExists(Path(path)) ? Encoding.UTF8.GetString(Store.ReadAllBytes(Path(path))) : null;

    public string ReadPast(string path, int moment) => Encoding.UTF8.GetString(Machine.Read(Anna, Path(path), moment));

    /// <summary>The kept contents on the disk.</summary>
    public IReadOnlyList<string> KeptFiles()
    {
        string directory = Directory + "/System/History";
        return global::System.IO.Directory.Exists(directory)
            ? [.. global::System.IO.Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).Where(file => !file.EndsWith("changes.log", StringComparison.Ordinal))]
            : [];
    }

    public void Dispose() => TestFolder.Delete(Directory);
}
