using System.Runtime.InteropServices;
using System.Text;
using TheSailOS.Core.Storage.Boot;

namespace TheSailOS.Core.Tests.Storage.Boot;

public sealed class BootFilesTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("sail-boot-").FullName;
    private readonly object _gate = new();
    private readonly List<int> _reports = [];

    public BootFilesTests()
    {
        Write("/disc/EFI/BOOT/BOOTX64.EFI", 300_001);
        Write("/disc/boot/limine/limine-bios.sys", 250_000);
        Write("/disc/boot/limine/limine-uefi-cd.bin", 10);
        Write("/disc/boot/TheSailOS.Kernel.elf", 1_500_003);
        File.WriteAllText(Disc + "/boot/limine/limine.conf", "timeout: 3\n");
        Directory.CreateDirectory(Disk);
    }

    private string Disc => _root + "/disc";

    private string Disk => _root + "/disk";

    [Fact]
    public void Install_EmptyVolume_HasWhatStartsIt()
    {
        BootFiles.Install(Disc, Disk, _gate, _reports.Add);

        foreach (string file in (string[])["/EFI/BOOT/BOOTX64.EFI", "/boot/limine/limine-bios.sys", "/boot/TheSailOS.Kernel.elf"])
        {
            Assert.Equal(File.ReadAllBytes(Disc + file), File.ReadAllBytes(Disk + file));
        }

        Assert.False(File.Exists(Disk + "/boot/limine/limine-uefi-cd.bin"));
        Assert.Equal(new BootMenu("TheSailOS.Kernel.elf"), BootFiles.ReadMenu(Disk));
        Assert.True(BootFiles.AreInstalled(Disk));
        Assert.False(BootFiles.AreInstalled(Disc));
        Assert.True(BootFiles.AreIn(Disc));
        Assert.Equal(100, _reports[^1]);
        Assert.Equal(_reports.Order(), _reports);
    }

    [Fact]
    public void IsFor_KernelOfAnotherProcessor_IsNot()
    {
        byte[] kernel = new byte[100];
        "\u007fELF"u8.CopyTo(kernel);
        kernel[18] = 183;
        File.WriteAllBytes(Disc + "/boot/TheSailOS.Kernel.elf", kernel);

        Assert.True(BootFiles.IsFor(Disc, Architecture.Arm64));
        Assert.False(BootFiles.IsFor(Disc, Architecture.X64));
        File.WriteAllBytes(Disc + "/boot/TheSailOS.Kernel.elf", new byte[5]);
        Assert.False(BootFiles.IsFor(Disc, Architecture.X64));
    }

    [Fact]
    public void Update_SameSystem_ChangesNothing()
    {
        BootFiles.Install(Disc, Disk, _gate, _reports.Add);

        Assert.False(BootFiles.Update(Disc, Disk, _gate, _reports.Add));

        Assert.Null(BootFiles.ReadMenu(Disk)!.Previous);
    }

    [Fact]
    public void Update_NewSystems_KeepTheOneBefore()
    {
        BootFiles.Install(Disc, Disk, _gate, _reports.Add);
        BootFiles.WriteMenu(Disk, new BootMenu("TheSailOS.Kernel.elf", null, 1600, 900));

        Write("/disc/boot/TheSailOS.Kernel.elf", 1_600_000);
        byte[] second = File.ReadAllBytes(Disc + "/boot/TheSailOS.Kernel.elf");
        Assert.True(BootFiles.Update(Disc, Disk, _gate, _reports.Add));
        Assert.Equal(new BootMenu("TheSailOS.Kernel.2.elf", "TheSailOS.Kernel.elf", 1600, 900), BootFiles.ReadMenu(Disk));
        Assert.Equal(second, File.ReadAllBytes(Disk + "/boot/TheSailOS.Kernel.2.elf"));

        Write("/disc/boot/TheSailOS.Kernel.elf", 1_700_000);
        Assert.True(BootFiles.Update(Disc, Disk, _gate, _reports.Add));
        Assert.Equal(new BootMenu("TheSailOS.Kernel.elf", "TheSailOS.Kernel.2.elf", 1600, 900), BootFiles.ReadMenu(Disk));
        Assert.Equal(second, File.ReadAllBytes(Disk + "/boot/TheSailOS.Kernel.2.elf"));
    }

    [Fact]
    public void Update_DiscCannotBeRead_StartsTheOldSystemAsBefore()
    {
        BootFiles.Install(Disc, Disk, _gate, _reports.Add);
        Write("/disc/boot/TheSailOS.Kernel.elf", 1_600_000);
        int calls = 0;

        Assert.Throws<IOException>(() => BootFiles.Update(Disc, Disk, _gate, _ => throw new IOException($"taken out {++calls}")));

        Assert.Equal(new BootMenu("TheSailOS.Kernel.elf"), BootFiles.ReadMenu(Disk));
        Assert.Equal(1_500_003, new FileInfo(Disk + "/boot/TheSailOS.Kernel.elf").Length);
    }

    [Theory]
    [InlineData(null, 0, 0)]
    [InlineData("TheSailOS.Kernel.2.elf", 1920, 1080)]
    public void Menu_WrittenAndRead_IsTheSameAndHasOneLength(string? previous, int width, int height)
    {
        var menu = new BootMenu("TheSailOS.Kernel.elf", previous, width, height);

        byte[] bytes = menu.ToBytes();

        Assert.Equal(BootMenu.Length, bytes.Length);
        string text = Encoding.ASCII.GetString(bytes);
        Assert.Equal(menu, BootMenu.Parse(text));
        string first = text.Split("\n/")[1];
        Assert.Equal(width > 0, first.Contains($"resolution: {width}x{height}x32", StringComparison.Ordinal));
        Assert.Equal(previous is not null, text.Contains("previous version", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("timeout: 0")]
    [InlineData("# TheSailOS starts a.elf")]
    [InlineData("# TheSailOS starts a.elf - x 0")]
    [InlineData("# TheSailOS starts ../../a.elf - 0 0")]
    public void Parse_SomethingElse_IsNoMenu(string text) => Assert.Null(BootMenu.Parse(text));

    [Fact]
    public void Join_LoaderAndDisk_KeepsThePartitions()
    {
        byte[] loader = new byte[BootSector.Count * BootSector.SectorSize];
        loader.AsSpan().Fill(7);
        "LIMINE"u8.CopyTo(loader.AsSpan(3));
        (loader[510], loader[511]) = (0x55, 0xAA);
        byte[] disk = new byte[512];
        disk.AsSpan().Fill(9);

        byte[] joined = BootSector.Join(loader, disk);

        Assert.True(BootSector.IsLoader(joined));
        Assert.All(joined[440..510], value => Assert.Equal(9, value));
        Assert.Equal(7, joined[439]);
        Assert.Equal(loader[512..], joined[512..]);
        Assert.Throws<ArgumentException>(() => BootSector.Join(disk, disk));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private void Write(string path, int length)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_root + path)!);
        byte[] bytes = new byte[length];
        new Random(length).NextBytes(bytes);
        File.WriteAllBytes(_root + path, bytes);
    }
}
