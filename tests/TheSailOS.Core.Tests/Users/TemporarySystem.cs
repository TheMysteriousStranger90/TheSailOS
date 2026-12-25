using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Tests.Users;

/// <summary>A complete system on a temporary volume, with password hashing cheap enough for tests.</summary>
internal sealed class TemporarySystem : IDisposable
{
    public const string AdminPassword = "correct horse";
    public const string AnnaPassword = "battery staple";

    public TemporarySystem(bool withUsers = true)
    {
        Directory = global::System.IO.Directory.CreateTempSubdirectory("sail-tests-").FullName;
        System = Open();
        if (withUsers)
        {
            System.Users.Create("root", AdminPassword, isAdministrator: true);
            System.Users.Create("anna", AnnaPassword, isAdministrator: false);
        }
    }

    public string Directory { get; }

    public FakeClock Clock { get; } = new();

    public SailSystem System { get; private set; }

    /// <summary>Reads everything from the disk again, as after a restart.</summary>
    public SailSystem Reopen() => System = Open();

    public string ReadFile(string path) => File.ReadAllText(Directory + path);

    public void WriteFile(string path, string text)
    {
        global::System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Directory + path)!);
        File.WriteAllText(Directory + path, text, new UTF8Encoding(false));
    }

    public void Dispose() => global::System.IO.Directory.Delete(Directory, recursive: true);

    private SailSystem Open() => SailSystem.Open(Directory, Clock, new PasswordHasher(memoryKib: 64, iterations: 1));
}
