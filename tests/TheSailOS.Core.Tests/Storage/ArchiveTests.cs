using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Storage;

public sealed class ArchiveTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    [Fact]
    public void Zip_WithDirectories_IsUnpackedAsOneStep()
    {
        byte[] large = new byte[2_000_000];
        new Random(1).NextBytes(large);
        WriteZip("photos.zip", ("readme.txt", "hello"u8.ToArray()), ("Sea/Deep/fish.bin", large), ("Sea/empty.txt", []), ("What? <now>.txt", "odd"u8.ToArray()));

        Assert.Equal(0, _shell.Execute("unzip photos.zip"));

        Assert.Equal("/Home/anna/photos\n", _shell.Output);
        Assert.Equal("hello", Read("photos/readme.txt"));
        Assert.Equal(large, File.ReadAllBytes(OnDisk("photos/Sea/Deep/fish.bin")));
        Assert.Equal("", Read("photos/Sea/empty.txt"));
        Assert.Equal("odd", Read("photos/What_ _now_.txt"));
        Assert.Equal("anna", _shell.System.Files.GetEntry(_shell.Session!.Identity, SailPath.Parse("/Home/anna/photos/Sea/empty.txt")).Ownership.Owner);

        // Nothing is overwritten, and it is taken back as a whole.
        Assert.Equal(0, _shell.Execute("unzip photos.zip"));
        Assert.Equal("/Home/anna/photos (2)\n", _shell.Output);
        Assert.Equal(0, _shell.Execute("undo"));
        Assert.False(Directory.Exists(OnDisk("photos (2)")));
        Assert.True(Directory.Exists(OnDisk("photos")));
        AssertNothingIsLeft();
    }

    [Fact]
    public void Zip_Listed_WritesNothing()
    {
        WriteZip("a.zip", ("one.txt", new byte[10]), ("Dir/two.txt", new byte[2048]));

        Assert.Equal(0, _shell.Execute("unzip -l a.zip"));

        Assert.Equal("      10 B  one.txt\n   2.0 KiB  Dir/two.txt\n".Replace("2.0 KiB", ByteText.Format(2048).PadLeft(7), StringComparison.Ordinal), _shell.Output);
        Assert.False(Directory.Exists(OnDisk("a")));
    }

    [Theory]
    [InlineData("../../../System/users.db")]
    [InlineData("a/../../evil.txt")]
    [InlineData("..\\evil.txt")]
    public void Zip_NameLeadsOut_UnpacksNothing(string name)
    {
        WriteZip("bad.zip", ("good.txt", [1]), (name, [2]));

        Assert.NotEqual(0, _shell.Execute("unzip bad.zip"));

        Assert.Contains("outside", _shell.Error, StringComparison.Ordinal);
        Assert.False(Directory.Exists(OnDisk("bad")));
        Assert.False(File.Exists(OnDisk("evil.txt")));
        AssertNothingIsLeft();
    }

    [Theory]
    [InlineData("/etc/passwd", "etc/passwd")]
    [InlineData("C:\\Windows\\a.txt", "C_/Windows/a.txt")]
    [InlineData("./x/./y.txt", "x/y.txt")]
    public void Zip_AbsoluteNames_StayInside(string name, string expected)
    {
        WriteZip("odd.zip", (name, "x"u8.ToArray()));

        Assert.Equal(0, _shell.Execute("unzip odd.zip"));

        Assert.Equal("x", Read("odd/" + expected));
    }

    [Fact]
    public void Zip_Links_AreLeftOut()
    {
        using (ZipArchive archive = ZipFile.Open(OnDisk("links.zip"), ZipArchiveMode.Create))
        {
            ZipArchiveEntry link = archive.CreateEntry("photo.jpg");
            link.ExternalAttributes = unchecked((int)0xA1FF0000);
            using (Stream target = link.Open())
            {
                target.Write("/mnt/System/users.db"u8);
            }

            using Stream file = archive.CreateEntry("a.txt").Open();
            file.Write("a"u8);
        }

        Assert.Equal(0, _shell.Execute("unzip links.zip"));

        Assert.Contains("1 links", _shell.Error, StringComparison.Ordinal);
        Assert.Equal(["a.txt"], Directory.GetFiles(OnDisk("links")).Select(static file => Path.GetFileName(file)));
    }

    [Fact]
    public void Tar_PackedOrNot_IsUnpacked()
    {
        foreach (string name in (string[])["ship.tar", "ship.tgz", "ship.tar.gz"])
        {
            using (FileStream file = File.Create(OnDisk(name)))
            using (Stream stream = name == "ship.tar" ? file : new GZipStream(file, CompressionLevel.Fastest))
            using (var writer = new TarWriter(stream))
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.Directory, "deck/"));
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "deck/mast.txt") { DataStream = new MemoryStream("tall"u8.ToArray()) });
                writer.WriteEntry(new PaxTarEntry(TarEntryType.SymbolicLink, "deck/out") { LinkName = "/mnt/System" });
            }

            Assert.Equal(0, _shell.Execute($"unzip {name} /Home/anna/Documents"));
            Assert.Equal("tall", Read("Documents/ship/deck/mast.txt"));
            Assert.Single(Directory.GetFileSystemEntries(OnDisk("Documents/ship/deck")));
            _shell.Execute("rm -r Documents/ship");
        }
    }

    [Fact]
    public void Gz_SingleFile_GoesBesideIt()
    {
        byte[] text = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("the same line again and again\n", 50_000)));
        WriteGz("log.txt.gz", text);

        Assert.Equal(0, _shell.Execute("unzip log.txt.gz"));

        Assert.Equal(text, File.ReadAllBytes(OnDisk("log.txt")));
    }

    [Fact]
    public void Damaged_AtAnyPlace_LeavesNothing()
    {
        WriteZip("a.zip", ("one.txt", Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000)))), ("two.txt", new byte[5000]));
        byte[] whole = File.ReadAllBytes(OnDisk("a.zip"));
        WriteGz("b.gz", Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, 3000))));
        byte[] packed = File.ReadAllBytes(OnDisk("b.gz"));
        var random = new Random(6);
        for (int i = 0; i < 60; i++)
        {
            byte[] damaged = [.. whole];
            damaged[random.Next(damaged.Length)] ^= (byte)random.Next(1, 256);
            File.WriteAllBytes(OnDisk("damaged.zip"), i % 3 == 0 ? whole[..random.Next(whole.Length)] : damaged);
            _shell.Execute("unzip damaged.zip; rm -r damaged");
            File.WriteAllBytes(OnDisk("cut.gz"), packed[..random.Next(1, packed.Length)]);
            Assert.NotEqual(0, _shell.Execute("unzip cut.gz"));
            Assert.False(File.Exists(OnDisk("cut")));
        }

        AssertNothingIsLeft();
    }

    /// <summary>A file of some kilobytes that would fill every disk.</summary>
    [Fact]
    public void Bomb_LargerThanTheDisk_StopsInTime()
    {
        WriteGz("bomb.gz", new byte[60_000_000]);
        ((FakeDisks)_shell.Runtime.Disks).FreeSpace = 5 * 1024 * 1024;

        Assert.NotEqual(0, _shell.Execute("unzip bomb.gz"));

        Assert.Contains("not enough room", _shell.Error, StringComparison.Ordinal);
        AssertNothingIsLeft();
    }

    [Fact]
    public void Unpack_IntoAForeignDirectory_IsDenied()
    {
        WriteZip("a.zip", ("one.txt", [1]));

        Assert.Equal(ExitCode.Denied, _shell.Execute("unzip a.zip /System"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("unzip a.zip /Home"));
        _shell.LogInAs("root").Execute("chmod 700 /Home/anna");
        _shell.System.Users.Create("boris", "boris sails too", isAdministrator: false);
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("boris").Execute("unzip /Home/anna/a.zip"));
    }

    public void Dispose() => _shell.Dispose();

    private void WriteZip(string name, params ReadOnlySpan<(string Name, byte[] Contents)> files)
    {
        using ZipArchive archive = ZipFile.Open(OnDisk(name), ZipArchiveMode.Create);
        foreach ((string file, byte[] contents) in files)
        {
            using Stream entry = archive.CreateEntry(file).Open();
            entry.Write(contents);
        }
    }

    private void WriteGz(string name, byte[] contents)
    {
        using FileStream file = File.Create(OnDisk(name));
        using var packed = new GZipStream(file, CompressionLevel.Fastest);
        packed.Write(contents);
    }

    private void AssertNothingIsLeft()
    {
        SailPath aside = SailPath.Parse("/System/Transfers");
        Assert.Empty(_shell.System.Transfers.Running);
        Assert.False(_shell.System.Store.DirectoryExists(aside) && _shell.System.Store.GetNames(aside).Count > 0);
    }

    private string Read(string path) => File.ReadAllText(OnDisk(path));

    private string OnDisk(string path) => _shell.Volume.Directory + "/Home/anna/" + path;
}
