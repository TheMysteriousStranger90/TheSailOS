using System.Text;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Storage;

public sealed class VolumeTests : IDisposable
{
    private readonly ShellHarness _shell = new();
    private readonly List<FakeStick> _sticks = [];
    private readonly SessionEntry _anna;

    public VolumeTests()
    {
        _shell.LogInAs("anna");
        _anna = _shell.Runtime.Sessions.Add(_shell.Session!, console: 1);
    }

    private VolumeManager Volumes => _shell.Runtime.Volumes;

    [Fact]
    public void Refresh_StickPluggedIn_IsAnnouncedButNotOpened()
    {
        FakeStick stick = PlugIn("KINGSTON");

        VolumeEntry entry = Assert.Single(Volumes.Entries);
        Assert.Equal("KINGSTON", entry.Name);
        Assert.False(entry.IsOpen);
        Assert.False(stick.IsMounted);
        Assert.True(_anna.Session.Messages.TryDequeue(out string? message));
        Assert.Contains("mount KINGSTON", message, StringComparison.Ordinal);
        Assert.Equal(0, _shell.Execute("ls /Media"));
        Assert.Equal("", _shell.Output);
    }

    [Fact]
    public void Mount_UserAtTheMachine_WorksWithTheFiles()
    {
        FakeStick stick = PlugIn("KINGSTON");
        File.WriteAllText(Path.Combine(stick.Directory, "Letter.txt"), "from outside");

        Assert.Equal(0, _shell.Execute("mount kingston; cat /Media/KINGSTON/letter.txt"));
        Assert.Contains("from outside", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(0, _shell.Execute("cd /media/kingston; write new.txt hello; mkdir Pictures; cp Letter.txt ~; mv ~/Letter.txt Pictures"));
        Assert.Equal("hello", File.ReadAllText(Path.Combine(stick.Directory, "new.txt")).TrimEnd());
        Assert.Equal("from outside", File.ReadAllText(Path.Combine(stick.Directory, "Pictures", "Letter.txt")));
        Assert.False(_shell.System.Store.FileExists(SailPath.Parse("/Home/anna/Letter.txt")));

        Assert.Equal(0, _shell.Execute("eject /Media/KINGSTON"));
        Assert.False(stick.IsMounted);
        Assert.NotEqual(0, _shell.Execute("ls /Media/KINGSTON"));
    }

    [Fact]
    public void Open_ByAnotherUser_IsDenied()
    {
        PlugIn("SECRETS");
        _shell.Execute("mount SECRETS; write /Media/SECRETS/a.txt mine");
        CreateBoris();

        _shell.LogInAs("boris");
        _shell.Runtime.Sessions.Add(_shell.Session!, console: 2);
        Assert.Equal(ExitCode.Denied, _shell.Execute("mount SECRETS"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("ls /Media/SECRETS"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("cat /Media/SECRETS/a.txt"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("eject SECRETS"));

        _shell.LogInAs("root");
        Assert.Equal(0, _shell.Execute("cat /Media/SECRETS/a.txt; eject SECRETS"));
    }

    /// <summary>Somebody who comes over the network must not get at the stick that another one has just put in.</summary>
    [Fact]
    public void Open_NotAtTheMachine_IsDenied()
    {
        PlugIn("KINGSTON");
        CreateBoris();

        _shell.LogInAs("boris");
        Assert.Equal(ExitCode.Denied, _shell.Execute("mount KINGSTON"));
        Assert.False(Volumes.Entries[0].IsOpen);
    }

    [Fact]
    public void Disc_IsReadableForEverybodyAndWritableForNobody()
    {
        FakeStick disc = PlugIn("PHOTOS", MediaKind.Disc, "cdrom0p0");
        File.WriteAllText(Path.Combine(disc.Directory, "a.txt"), "on a disc");
        Assert.Equal(0, _shell.Execute("mount PHOTOS"));
        CreateBoris();

        foreach (string user in (string[])["boris", "root"])
        {
            _shell.LogInAs(user);
            Assert.Equal(0, _shell.Execute("mount PHOTOS; cat /Media/PHOTOS/a.txt"));
            Assert.Equal(ExitCode.Denied, _shell.Execute("write /Media/PHOTOS/a.txt changed"));
            Assert.Equal(ExitCode.Denied, _shell.Execute("write /Media/PHOTOS/b.txt new"));
            Assert.Equal(ExitCode.Denied, _shell.Execute("rm /Media/PHOTOS/a.txt"));
            Assert.Equal(ExitCode.Denied, _shell.Execute("mkdir /Media/PHOTOS/more"));
        }

        Assert.Equal("on a disc", File.ReadAllText(Path.Combine(disc.Directory, "a.txt")));
    }

    [Theory]
    [InlineData("rm -r /Media/KINGSTON")]
    [InlineData("rm -r /Media")]
    [InlineData("mv /Media/KINGSTON /Media/other")]
    [InlineData("mkdir /Media/other")]
    [InlineData("write /Media/a.txt text")]
    [InlineData("setpermissions /Media/KINGSTON 777")]
    [InlineData("setpermissions /Media/KINGSTON/a.txt 777")]
    [InlineData("cat /Media/KINGSTON/../../System/users.db")]
    public void Media_ItsOwnDirectories_StayAsTheyAre(string command)
    {
        FakeStick stick = PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON; write /Media/KINGSTON/a.txt text");

        Assert.NotEqual(0, _shell.Execute(command));
        Assert.True(File.Exists(Path.Combine(stick.Directory, "a.txt")));
        Assert.Equal(["KINGSTON"], _shell.System.Store.GetNames(VolumeTable.Directory));
    }

    /// <summary>
    /// Whoever makes a disc may put a link to the users of the system on it. The path of the link is allowed to everybody, so
    /// it must lead nowhere.
    /// </summary>
    [Theory]
    [InlineData("cat /Media/HOLIDAYS/photo.jpg")]
    [InlineData("cat /Media/HOLIDAYS/album/users.db")]
    [InlineData("ls /Media/HOLIDAYS/album")]
    [InlineData("cd /Media/HOLIDAYS/album")]
    [InlineData("cp /Media/HOLIDAYS/photo.jpg ~")]
    [InlineData("cp /Media/HOLIDAYS/album ~/album")]
    [InlineData("write /Media/HOLIDAYS/photo.jpg changed")]
    [InlineData("write /Media/HOLIDAYS/album/new.txt text")]
    [InlineData("checksum /Media/HOLIDAYS/photo.jpg")]
    [InlineData("rm /Media/HOLIDAYS/photo.jpg")]
    public void Links_OnAVolume_LeadNowhere(string command)
    {
        FakeStick stick = PlugIn("HOLIDAYS");
        File.WriteAllText(Path.Combine(stick.Directory, "photo.jpg"), "the secret");
        Directory.CreateDirectory(Path.Combine(stick.Directory, "album"));
        File.WriteAllText(Path.Combine(stick.Directory, "album", "users.db"), "the secret");
        File.WriteAllText(Path.Combine(stick.Directory, "readme.txt"), "harmless");
        stick.Links.UnionWith(["photo.jpg", "album"]);
        foreach (string user in (string[])["anna", "root"])
        {
            _shell.LogInAs(user);
            Assert.Equal(0, _shell.Execute("mount HOLIDAYS; ls /Media/HOLIDAYS"));
            Assert.DoesNotContain("photo.jpg", _shell.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("album", _shell.Output, StringComparison.Ordinal);

            Assert.NotEqual(0, _shell.Execute(command));
            Assert.DoesNotContain("secret", _shell.Seen, StringComparison.Ordinal);
        }

        Assert.Equal("the secret", File.ReadAllText(Path.Combine(stick.Directory, "photo.jpg")));
        Assert.Equal(["users.db"], Directory.GetFiles(Path.Combine(stick.Directory, "album")).Select(static file => Path.GetFileName(file)));
        Assert.Equal(0, _shell.Execute("cat /Media/HOLIDAYS/readme.txt"));
    }

    /// <summary>All three have the same mark. Cosmos opens each of them and would destroy an ext4 by writing.</summary>
    [Theory]
    [InlineData(0x0, 0x2, 0x3, 1, MediaFormat.Ext2)]
    [InlineData(0x0, 0x0, 0x0, 1, MediaFormat.Ext2)]
    [InlineData(0x38, 0x2, 0x3, 1, MediaFormat.Ext2ReadOnly)] // mkfs.ext2 as it is
    [InlineData(0x0, 0x2, 0x3, 0, MediaFormat.Ext2ReadOnly)] // not cleanly closed
    [InlineData(0x3C, 0x2, 0x3, 1, MediaFormat.Ext2ReadOnly)] // ext3
    [InlineData(0x3C, 0x6, 0x3, 1, MediaFormat.Unknown)] // ext3 with something in its journal
    [InlineData(0x3C, 0x2C2, 0x46B, 1, MediaFormat.Unknown)] // ext4
    [InlineData(0x0, 0x2, 0x400, 1, MediaFormat.Ext2ReadOnly)] // something of tomorrow
    public void Label_LinuxVolumes_AreToldApart(uint compatible, uint incompatible, uint forWriting, ushort state, MediaFormat expected)
    {
        foreach (int sectorSize in (int[])[512, 4096])
        {
            byte[] volume = new byte[8192];
            BitConverter.TryWriteBytes(volume.AsSpan(1024 + 56), (ushort)0xEF53);
            BitConverter.TryWriteBytes(volume.AsSpan(1024 + 58), state);
            BitConverter.TryWriteBytes(volume.AsSpan(1024 + 92), compatible);
            BitConverter.TryWriteBytes(volume.AsSpan(1024 + 96), incompatible);
            BitConverter.TryWriteBytes(volume.AsSpan(1024 + 100), forWriting);
            "penguin"u8.CopyTo(volume.AsSpan(1024 + 120));

            Assert.Equal((expected, "penguin"), VolumeLabel.Read(sectorSize, (sector, count) => volume.AsSpan((int)sector * sectorSize, count * sectorSize).ToArray()));
        }
    }

    [Fact]
    public void FormatStick_AsksForTheNameAgain()
    {
        PlugIn("OLD");

        Assert.NotEqual(0, _shell.Execute("formatstick -n Music usb0", "usb1"));
        Assert.Null(Disks.Formatted);
        Assert.Equal(0, _shell.Execute("formatstick -n 'My Music, 2026' usb0", "usb0"));
        Assert.Equal(("usb0", MediaFormat.Fat, "MY MUSIC 20"), Disks.Formatted);
        Assert.Equal(0, _shell.Execute("formatstick -t ext2 -n Music usb0", "usb0"));
        Assert.Equal(("usb0", MediaFormat.Ext2, "Music"), Disks.Formatted);
        Assert.Contains(_shell.System.Log.ReadLast(2), static line => line.Contains("anna\tStick usb0 erased", StringComparison.Ordinal));
    }

    [Fact]
    public void FormatStick_OpenOrSystemDiskOrFromAfar_IsRefused()
    {
        PlugIn("OLD");
        _shell.Execute("mount OLD");
        Assert.Equal(ExitCode.Failure, _shell.Execute("formatstick usb0"));
        Assert.Contains("eject", _shell.Error, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.Execute("eject OLD; formatstick sata0"));
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute("formatstick -t ntfs usb0"));

        CreateBoris();
        _shell.LogInAs("boris");
        Assert.Equal(ExitCode.Failure, _shell.Execute("formatstick usb0"));
        Assert.Throws<InvalidOperationException>(() => Volumes.Format(_shell.Session!.Identity, "usb0", MediaFormat.Fat, ""));
        Assert.Null(Disks.Formatted);
    }

    [Fact]
    public void Undo_AfterMovingToAStick_BringsTheFileBack()
    {
        FakeStick stick = PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON; write a.txt precious; mv a.txt /Media/KINGSTON");
        Assert.True(File.Exists(Path.Combine(stick.Directory, "a.txt")));

        Assert.Equal(0, _shell.Execute("undo; cat a.txt"));
        Assert.Contains("precious", _shell.Output, StringComparison.Ordinal);
    }

    /// <summary>What happens on a stick has no history: it may be in another machine when somebody wants it back.</summary>
    [Fact]
    public void History_ChangesOnAStick_AreNotKept()
    {
        PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON; write before.txt x");
        int steps = _shell.System.History.Steps.Count;

        Assert.Equal(0, _shell.Execute("cd /Media/KINGSTON; write a.txt 1; write a.txt 2; mkdir d; mv a.txt d; rm d/a.txt"));

        Assert.Equal(steps, _shell.System.History.Steps.Count);
        Assert.DoesNotContain("/Media/", Encoding.UTF8.GetString(_shell.System.Store.ReadAllBytes(PermissionCatalog.DatabasePath)), StringComparison.Ordinal);
    }

    [Fact]
    public void Refresh_PulledOut_IsGoneAndSaid()
    {
        PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON");
        _anna.Session.Messages.Clear();

        PullOut();

        Assert.Empty(Volumes.Entries);
        Assert.Empty(_shell.System.Store.Volumes.Volumes);
        Assert.True(_anna.Session.Messages.TryDequeue(out string? message));
        Assert.Contains("without 'eject'", message, StringComparison.Ordinal);
        Assert.NotEqual(0, _shell.Execute("ls /Media/KINGSTON"));
        Assert.Contains(_shell.System.Log.ReadLast(3), static line => line.Contains("removed without being ejected", StringComparison.Ordinal));
    }

    /// <summary>Another stick at the same port must not appear as the one before.</summary>
    [Fact]
    public void Refresh_ExchangedBetweenTwoLooks_IsNoticed()
    {
        PlugIn("FIRST");
        _shell.Execute("mount FIRST");
        lock (Disks.Sticks)
        {
            Disks.Sticks.Clear();
        }

        PlugIn("SECOND");

        VolumeEntry entry = Assert.Single(Volumes.Entries);
        Assert.Equal("SECOND", entry.Name);
        Assert.False(entry.IsOpen);
    }

    [Fact]
    public void Refresh_OwnerHasLoggedOut_ClosesIt()
    {
        FakeStick stick = PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON");
        Assert.True(stick.IsMounted);

        _shell.Runtime.Sessions.Remove(_anna);
        Volumes.Refresh();

        Assert.False(stick.IsMounted);
        Assert.False(Assert.Single(Volumes.Entries).IsOpen);
    }

    [Fact]
    public void Names_SameOrStrange_AreMadeUsable()
    {
        PlugIn("DATA", id: "usb0p0");
        PlugIn("DATA", id: "usb1p0");
        PlugIn("", id: "usb2p0");
        PlugIn("A/B:C.", id: "usb3p0");

        Assert.Equal(["DATA", "DATA (2)", "USB", "ABC"], Volumes.Entries.Select(static entry => entry.Name));
    }

    [Fact]
    public void Open_UnknownFormat_SaysSo()
    {
        PlugIn("X", isKnown: false);

        Assert.Equal(0, _shell.Execute("mount"));
        Assert.Contains("unknown format", _shell.Output, StringComparison.Ordinal);
        Assert.NotEqual(0, _shell.Execute("mount USB"));
        Assert.Contains("does not know", _shell.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void Trash_FileOnAStick_IsRefused()
    {
        FakeStick stick = PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON; write /Media/KINGSTON/a.txt text");

        Assert.NotEqual(0, _shell.Execute("trash /Media/KINGSTON/a.txt"));
        Assert.True(File.Exists(Path.Combine(stick.Directory, "a.txt")));
    }

    [Fact]
    public void Copy_ThatFails_LeavesNothingBehind()
    {
        FakeStick stick = PlugIn("KINGSTON");
        _shell.Execute("mount KINGSTON");
        Directory.CreateDirectory(Path.Combine(stick.Directory, "Folder"));
        string locked = Path.Combine(stick.Directory, "Folder", "b.bin");
        File.WriteAllText(Path.Combine(stick.Directory, "Folder", "a.bin"), "a");
        using (new FileStream(locked, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            Assert.NotEqual(0, _shell.Execute("cp -r /Media/KINGSTON/Folder ~"));
        }

        Assert.False(_shell.System.Store.DirectoryExists(SailPath.Parse("/Home/anna/Folder")));
    }

    [Theory]
    [InlineData("NTFS    ")]
    [InlineData("EXFAT   ")]
    public void Label_OtherSystems_AreNotTakenForFat(string name)
    {
        byte[] boot = new byte[512];
        Encoding.ASCII.GetBytes(name).CopyTo(boot, 3);
        (boot[510], boot[511]) = (0x55, 0xAA);
        if (name.StartsWith('N'))
        {
            (boot[12], boot[13]) = (2, 8);
        }

        Assert.Equal((MediaFormat.Unknown, ""), VolumeLabel.Read(512, (_, count) => boot));
    }

    [Fact]
    public void Label_RandomSectors_NeverThrowSomethingUnexpected()
    {
        var random = new Random(4);
        for (int i = 0; i < 3000; i++)
        {
            _ = VolumeLabel.Read(i % 2 == 0 ? 512 : 2048, (_, count) =>
            {
                byte[] sectors = new byte[count * (i % 2 == 0 ? 512 : 2048)];
                random.NextBytes(sectors);
                (sectors[510], sectors[511]) = (0x55, 0xAA);
                (sectors[11], sectors[12], sectors[13], sectors[16]) = (0, (byte)(i % 2 == 0 ? 2 : 8), 4, 2);
                return sectors;
            });
        }
    }

    public void Dispose()
    {
        _shell.Dispose();
        _sticks.ForEach(static stick => stick.Dispose());
    }

    private FakeDisks Disks => (FakeDisks)_shell.Runtime.Disks;

    private void CreateBoris() => _shell.System.Users.Create("boris", "boris sails too", isAdministrator: false);

    private FakeStick PlugIn(string label, MediaKind kind = MediaKind.Usb, string id = "usb0p0", bool isKnown = true)
    {
        var stick = new FakeStick(label, kind, id, isKnown);
        _sticks.Add(stick);
        lock (Disks.Sticks)
        {
            Disks.Sticks.Add(stick);
        }

        Volumes.Refresh();
        return stick;
    }

    private void PullOut()
    {
        lock (Disks.Sticks)
        {
            Disks.Sticks.Clear();
        }

        Volumes.Refresh();
    }
}
