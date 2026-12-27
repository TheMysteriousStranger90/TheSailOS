using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Users;

/// <summary>A complete system on a temporary volume, with password hashing cheap enough for tests.</summary>
internal sealed class TemporarySystem : IDisposable
{
    public const string AdminPassword = "correct horse";
    public const string AnnaPassword = "battery staple";

    private readonly bool _isLive;

    public TemporarySystem(bool withUsers = true, bool isLive = false)
    {
        _isLive = isLive;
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

    /// <summary>Reads a file that another thread may just be writing. The disk of the kernel has a lock for that.</summary>
    public string ReadFile(string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(Directory + path);
            }
            catch (IOException exception) when (attempt < 100 && exception is not (FileNotFoundException or DirectoryNotFoundException))
            {
                Thread.Sleep(20);
            }
        }
    }

    public void WriteFile(string path, string text)
    {
        global::System.IO.Directory.CreateDirectory(Path.GetDirectoryName(Directory + path)!);
        File.WriteAllText(Directory + path, text, new UTF8Encoding(false));
    }

    public void Dispose() => TestFolder.Delete(Directory);

    private SailSystem Open() => SailSystem.Open(Directory, Clock, new PasswordHasher(memoryKib: 64, iterations: 1), isLive: _isLive);
}
