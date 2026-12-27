using System.Text;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Packages;

public sealed class PackageTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    public PackageTests() => _shell.Runtime.Sessions.Add(Session, console: 1);

    private PackageManager Packages => _shell.Runtime.Packages;

    private ShellSession Session => _shell.Session!;

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Command_FromTheTemplate_IsPackedInstalledAndRun()
    {
        _shell.Volume.WriteFile("/Home/anna/text.txt", "the sea the wind The boat");
        Assert.Equal(0, _shell.Execute("package new words && package pack words && rm -f words; package install words-1.0.sailpkg", "yes"));
        Assert.Contains("read files in ~", _shell.Output, StringComparison.Ordinal);

        Assert.Equal(0, _shell.Execute("words text.txt | head -n 2"));
        Assert.Equal("    3  the\n    1  boat\n", _shell.Output);
        Assert.Equal(0, _shell.Execute("echo b a b | words"));
        Assert.Equal("    2  b\n    1  a\n", _shell.Output);
        Assert.Equal(0, _shell.Execute("which words; package"));
        Assert.Contains("words: package words 1.0", _shell.Output, StringComparison.Ordinal);

        // What was allowed can be taken back.
        Assert.Equal(0, _shell.Execute("package deny words 1"));
        Assert.Equal(1, _shell.Execute("words text.txt"));
        Assert.Contains("words is not allowed to do this: read /Home/anna/text.txt", _shell.Error, StringComparison.Ordinal);

        Assert.Equal(0, _shell.Execute("package remove words"));
        Assert.Equal(ExitCode.CommandNotFound, _shell.Execute("words text.txt"));
        Assert.Equal(0, _shell.Execute("undo"));
        Assert.Equal(0, _shell.Execute("echo a | words"));
    }

    [Fact]
    public void Install_UserSaysNo_NothingIsThere()
    {
        _shell.Execute("package new words");

        Assert.Equal(1, _shell.Execute("package install words", "no"));

        Assert.Empty(Packages.List(Session));
        Assert.Equal(0, _shell.Execute("package install -y words"));
        Assert.Single(Packages.List(Session));
    }

    [Fact]
    public void Install_NewVersion_AsksOnlyForWhatIsNew()
    {
        InstalledPackage first = Install("allow = notify\nallow = sound", "print(1)", "notify");
        Assert.Equal(["notify"], first.Granted.Select(static permission => permission.ToString()));

        Write("tool", "version = 2.0\nallow = notify\nallow = sound\nallow = run ls", "print(2)");
        Assert.Equal(0, _shell.Execute("package install tool", "yes"));

        Assert.Contains("replaces 1.0", _shell.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("sounds", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(["notify", "run ls"], Packages.Find(Session, "tool")!.Granted.Select(static permission => permission.ToString()));
    }

    [Theory]
    [InlineData("name = tool\nversion = x", "version")]
    [InlineData("name = Tool", "cannot be the name")]
    [InlineData("name = ../x", "cannot be the name")]
    [InlineData("title = x", "has no name")]
    [InlineData("name = tool\nallow = everything", "line 2: 'everything' is no permission")]
    [InlineData("name = tool\nallow = read ../x", "is no permission")]
    [InlineData("name = tool\nallow = run rm -rf", "is no permission")]
    [InlineData("name = tool\nmain = ../../x.lua", "cannot be the name of a script")]
    [InlineData("name = tool\nname = other", "twice")]
    [InlineData("name = tool\nhello", "line 2")]
    [InlineData("name = tool\nmain = other.lua", "has no other.lua")]
    public void Read_WrongManifest_SaysWhatIsWrong(string manifest, string expected)
    {
        _shell.Volume.WriteFile("/Home/anna/tool/package.txt", manifest);
        _shell.Volume.WriteFile("/Home/anna/tool/main.lua", "");

        InvalidDataException exception = Assert.Throws<InvalidDataException>(() => Packages.Read(Session, SailPath.Parse("/Home/anna/tool")));

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Install_NameOfASystemCommand_IsRefused()
    {
        _shell.Execute("package new help");

        Assert.Equal(1, _shell.Execute("package install -y help"));

        Assert.Contains("has a command 'help' already", _shell.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("notes.txt", true, true)]
    [InlineData("a/../notes.txt", true, true)]
    [InlineData("../../../secret.txt", true, false)]
    [InlineData("~/Documents/a.txt", false, true)]
    [InlineData("~/Documents/a.txt", true, false)]
    [InlineData("~/Notes/a.txt", true, true)]
    [InlineData("~/secret.txt", false, false)]
    [InlineData("~/Documents/../secret.txt", false, false)]
    [InlineData("~/Notes/.hidden", false, false)]
    [InlineData("~/.packages.list", false, false)]
    [InlineData("~/.cookies", false, false)]
    [InlineData("/Home/ANNA/.cookies", false, false)]
    [InlineData("/system/users.db", false, false)]
    [InlineData("~/.packages/tool/main.lua", false, true)]
    [InlineData("~/.packages/tool/main.lua", true, false)]
    [InlineData("~/.packages/.data/other/a", false, false)]
    public void Resolve_Paths_OnlyWhatWasAllowed(string path, bool isWriting, bool isAllowed)
    {
        InstalledPackage package = Install("type = app\nallow = read ~/Documents\nallow = write ~/Notes\nallow = read /System", "", "read ~/Documents", "write ~/Notes", "read /System");
        var access = new PackageAccess(Session, package);

        if (isAllowed)
        {
            access.Resolve(path, isWriting);
        }
        else
        {
            Assert.Throws<UnauthorizedAccessException>(() => access.Resolve(path, isWriting));
        }
    }

    [Fact]
    public void Package_WithoutPermissions_ReachesNothingOutside()
    {
        using var server = new WebServer();
        server.Add("/", "secret");
        _shell.Volume.WriteFile("/Home/anna/secret.txt", "secret");
        Install("", $$"""
            print(pcall(sail.run, 'read', '~/secret.txt')) print(pcall(sail.fetch, '{{server["/"]}}')) print(pcall(sail.notify, 'x')) print(pcall(sail.beep))
            print(io.open('~/secret.txt')) print(sail.list('~')) print(pcall(os.remove, '/Home/anna/secret.txt')) print(pcall(require, '..secret'))
            local f <close> = io.open(sail.data .. '/own.txt', 'w') f:write('mine') print(#sail.list(sail.data))
            """);

        Assert.Equal(0, _shell.Execute("tool"));

        Assert.DoesNotContain("secret\n", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(7, _shell.Output.Split('\n').Count(static line => line.Contains("not allowed", StringComparison.Ordinal)));
        Assert.Empty(server.Requests);
        Assert.Equal("mine", _shell.Volume.ReadFile("/Home/anna/.packages/.data/tool/own.txt"));
        Assert.Equal("secret", _shell.Volume.ReadFile("/Home/anna/secret.txt"));
    }

    [Fact]
    public void Package_WithPermissions_ReachesWhatItNamed()
    {
        using var server = new WebServer();
        server.Add("/", "hello");
        InstalledPackage package = Install("allow = run echo\nallow = network 127.0.0.1\nallow = notify", $"print(sail.run('echo', '; ls', '$HOME')) print(sail.fetch('{server["/"]}').body) sail.notify('ready') print(pcall(sail.run, 'ls; echo'))", "run echo", "network 127.0.0.1", "notify");

        Assert.Equal(0, _shell.Execute("tool"));

        Assert.StartsWith("; ls $HOME\n\t0\nhello\nfalse\t", _shell.Output, StringComparison.Ordinal);
        Assert.Contains("ready", Assert.Single(Session.Messages), StringComparison.Ordinal);

        // Every server on the internet does not mean the router.
        var everywhere = new PackageAccess(Session, package with { Granted = [new PackageRight(PermissionKind.Network, "*"), new PackageRight(PermissionKind.Network, "*.example.com")] });
        Assert.False(everywhere.RequireNetwork("192.168.1.1"));
        Assert.True(new PackageAccess(Session, package).RequireNetwork("127.0.0.1"));
    }

    [Fact]
    public void Script_StartsItselfForEver_IsStopped()
    {
        _shell.Volume.WriteFile("/Home/anna/again.lua", "local text, code = sail.run('lua again.lua') io.write(text) os.exit(code)");

        Assert.NotEqual(0, _shell.Execute("lua again.lua"));

        Assert.Contains("nested at most", _shell.Output + _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_HostileArchive_IsRefused()
    {
        _shell.Volume.System.Files.WriteAllBytes(Session.Identity, SailPath.Parse("/Home/anna/evil.sailpkg"), ZipWriter.Write(new Dictionary<string, byte[]> { ["package.txt"] = "name = evil"u8.ToArray(), ["../../.profile"] = "rm"u8.ToArray(), ["main.lua"] = [] }));

        Assert.Equal(1, _shell.Execute("package install -y evil.sailpkg"));

        Assert.Empty(Packages.List(Session));
    }

    [Fact]
    public void ZipWriter_ItsFiles_CanBeReadByOthers()
    {
        byte[] zip = ZipWriter.Write(new Dictionary<string, byte[]> { ["a.txt"] = "hello"u8.ToArray(), ["sub/ü.txt"] = new byte[100_000] });

        using var archive = new System.IO.Compression.ZipArchive(new MemoryStream(zip));
        Assert.Equal(["a.txt", "sub/ü.txt"], archive.Entries.Select(static entry => entry.FullName));
        using var reader = new StreamReader(archive.Entries[0].Open());
        Assert.Equal("hello", reader.ReadToEnd());
        Assert.Equal(0xCBF43926, ZipWriter.GetChecksum("123456789"u8));
    }

    private InstalledPackage Install(string manifest, string main, params string[] granted)
    {
        Write("tool", manifest, main);
        PackageDraft draft = Packages.Read(Session, SailPath.Parse("/Home/anna/tool"));
        return Packages.Install(Session, draft, [.. draft.Manifest.Permissions.Where(permission => granted.Contains(permission.ToString()))]);
    }

    private void Write(string name, string manifest, string main)
    {
        _shell.Volume.WriteFile($"/Home/anna/{name}/package.txt", $"name = {name}\n{manifest}");
        _shell.Volume.WriteFile($"/Home/anna/{name}/main.lua", main);
    }
}
