using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Storage;

public sealed class FileTransferTests : IDisposable
{
    private const int LargeSize = 3_000_000;
    private static readonly SailPath s_aside = SailPath.Parse("/System/Transfers");

    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");
    private readonly FakeStick _stick = new("KINGSTON");

    public FileTransferTests()
    {
        _shell.Runtime.Sessions.Add(_shell.Session!, console: 1);
        ((FakeDisks)_shell.Runtime.Disks).Sticks.Add(_stick);
        _shell.Runtime.Volumes.Refresh();
        _shell.Execute("mount KINGSTON; mkdir Photos; mkdir Photos/Sea");
        Large = new byte[LargeSize];
        new Random(5).NextBytes(Large);
        File.WriteAllBytes(OnDisk("/Home/anna/Photos/big.bin"), Large);
        File.WriteAllBytes(OnDisk("/Home/anna/Photos/Sea/small.bin"), [1, 2, 3]);
    }

    private byte[] Large { get; }

    private FileTransfers Transfers => _shell.System.Transfers;

    private Identity Anna => _shell.Session!.Identity;

    [Theory]
    [InlineData("/Home/anna/Copy")]
    [InlineData("/Media/KINGSTON/Copy")]
    public void Copy_LargeDirectory_ArrivesCompleteAndTellsHowFarItIs(string target)
    {
        var seen = new List<long>();

        SailPath copy = Transfers.Copy(Anna, SailPath.Parse("/Home/anna/Photos"), SailPath.Parse(target), transfer =>
        {
            seen.Add(transfer.Done);
            Assert.Equal(LargeSize + 3, transfer.Size);
            Assert.Same(transfer, Assert.Single(Transfers.Running));

            // Under its name it exists only when it is complete.
            Assert.False(_shell.System.Store.Exists(SailPath.Parse(target)));
        });

        Assert.Equal(target, copy.Value);
        Assert.Equal(Large, _shell.System.Files.ReadAllBytes(Anna, copy.Combine("big.bin")));
        Assert.Equal([1, 2, 3], _shell.System.Files.ReadAllBytes(Anna, copy.Combine("Sea").Combine("small.bin")));
        Assert.Equal(seen.Order(), seen);
        Assert.Contains(seen, static done => done is > 0 and < LargeSize);
        Assert.Equal("anna", _shell.System.Files.GetEntry(Anna, copy.Combine("big.bin")).Ownership.Owner);
        AssertNothingIsLeft();
    }

    [Fact]
    public async Task Copy_WhileItRuns_OthersCanUseTheDisk()
    {
        int writes = 0;
        using var other = new Barrier(2);
        Task writer = Task.Run(() =>
        {
            other.SignalAndWait();
            while (Transfers.Running.Count > 0)
            {
                lock (_shell.System.Store.SyncRoot)
                {
                    writes++;
                }

                Thread.Yield();
            }
        }, TestContext.Current.CancellationToken);

        bool isFirst = true;
        Transfers.Copy(Anna, SailPath.Parse("/Home/anna/Photos"), SailPath.Parse("/Home/anna/Copy"), _ =>
        {
            Assert.False(Monitor.IsEntered(_shell.System.Store.SyncRoot));
            if (isFirst)
            {
                isFirst = false;
                other.SignalAndWait();
            }
        });

        await writer;
        Assert.True(writes > 3, $"The disk was free only {writes} times.");
    }

    [Theory]
    [InlineData("/Home/anna/Copy", false)]
    [InlineData("/Media/KINGSTON/Copy", false)]
    [InlineData("/Media/KINGSTON/Copy", true)]
    public void Cancel_InTheMiddle_LeavesEverythingAsItWas(string target, bool isMove)
    {
        int steps = _shell.System.History.Steps.Count;

        Assert.Throws<OperationCanceledException>(() => Start(target, isMove, static transfer =>
        {
            if (transfer.Done > 600_000)
            {
                transfer.Cancel();
            }
        }));

        Assert.False(_shell.System.Store.Exists(SailPath.Parse(target)));
        Assert.Equal(Large, File.ReadAllBytes(OnDisk("/Home/anna/Photos/big.bin")));
        Assert.Equal(steps, _shell.System.History.Steps.Count);
        AssertNothingIsLeft();
    }

    [Fact]
    public void Move_ToAStick_IsOneStepThatCanBeUndone()
    {
        _shell.Execute("mv Photos /Media/KINGSTON");
        Assert.False(Directory.Exists(OnDisk("/Home/anna/Photos")));
        Assert.Equal(Large, File.ReadAllBytes(Path.Combine(_stick.Directory, "Photos", "big.bin")));

        Assert.Equal(0, _shell.Execute("undo"));
        Assert.Equal(Large, File.ReadAllBytes(OnDisk("/Home/anna/Photos/big.bin")));
    }

    [Fact]
    public void Move_SourceChangesMeanwhile_IsNotDeleted()
    {
        Assert.Throws<IOException>(() => Start("/Media/KINGSTON/Photos", isMove: true, transfer =>
        {
            if (transfer.Done == transfer.Size)
            {
                File.WriteAllText(OnDisk("/Home/anna/Photos/Sea/small.bin"), "written after it was copied");
            }
        }));

        Assert.Equal("written after it was copied", File.ReadAllText(OnDisk("/Home/anna/Photos/Sea/small.bin")));
        Assert.False(Directory.Exists(Path.Combine(_stick.Directory, "Photos")));
        AssertNothingIsLeft();
    }

    [Fact]
    public void Copy_NameTakenMeanwhile_OverwritesNothing()
    {
        Assert.Throws<IOException>(() => Start("/Home/anna/Copy", isMove: false, transfer =>
        {
            if (transfer.Done == transfer.Size)
            {
                _shell.System.Store.WriteDirectly(SailPath.Parse("/Home/anna/Copy"), [9]);
            }
        }));

        Assert.Equal([9], File.ReadAllBytes(OnDisk("/Home/anna/Copy")));
        AssertNothingIsLeft();
    }

    [Fact]
    public void Copy_NoRoom_SaysItBeforeAndKeepsTheHistory()
    {
        ((FakeDisks)_shell.Runtime.Disks).FreeSpace = 1000;
        _shell.Execute("write a.txt old; write a.txt new");
        long kept = _shell.System.History.Usage.Bytes;

        Assert.NotEqual(0, _shell.Execute("cp Photos Copy"));

        Assert.Contains("not enough room", _shell.Error, StringComparison.Ordinal);
        Assert.Equal(kept, _shell.System.History.Usage.Bytes);
        AssertNothingIsLeft();
    }

    [Fact]
    public void Copy_ForeignFileInside_IsDeniedBeforeAnythingIsCopied()
    {
        _shell.LogInAs("root").Execute("setpermissions /Home/anna/Photos/big.bin 600; chown root /Home/anna/Photos/big.bin");
        _shell.LogInAs("anna");

        Assert.Equal(ExitCode.Denied, _shell.Execute("cp Photos Copy"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("cp /System /Home/anna"));
        AssertNothingIsLeft();
    }

    [Fact]
    public void Eject_WhileCopying_IsRefused()
    {
        Start("/Media/KINGSTON/Copy", isMove: false, transfer =>
        {
            if (transfer.Done > 0 && transfer.Done < 600_000)
            {
                Assert.NotEqual(0, _shell.Execute("eject KINGSTON"));
                Assert.Contains("in use", _shell.Error, StringComparison.Ordinal);
            }
        });

        Assert.Equal(0, _shell.Execute("eject KINGSTON"));
    }

    /// <summary>After a power failure the unfinished copy is nobody's.</summary>
    [Fact]
    public void Open_AfterAPowerFailure_RemovesWhatWasUnfinished()
    {
        Directory.CreateDirectory(OnDisk(s_aside.Value));
        File.WriteAllBytes(OnDisk(s_aside.Value + "/0123456789abcdef"), Large);

        SailSystem system = _shell.Volume.Reopen();

        Assert.False(system.Store.DirectoryExists(s_aside));
    }

    public void Dispose()
    {
        _shell.Dispose();
        _stick.Dispose();
    }

    private void Start(string target, bool isMove, Action<FileTransfer> onProgress)
    {
        SailPath source = SailPath.Parse("/Home/anna/Photos");
        if (isMove)
        {
            Transfers.Move(Anna, source, SailPath.Parse(target), onProgress);
        }
        else
        {
            Transfers.Copy(Anna, source, SailPath.Parse(target), onProgress);
        }
    }

    private void AssertNothingIsLeft()
    {
        Assert.Empty(Transfers.Running);
        Assert.False(_shell.System.Store.DirectoryExists(s_aside) && _shell.System.Store.GetNames(s_aside).Count > 0);
        Assert.DoesNotContain(Directory.GetFileSystemEntries(_stick.Directory), static entry => Path.GetFileName(entry).StartsWith(".copy-", StringComparison.Ordinal));
    }

    private string OnDisk(string path) => _shell.Volume.Directory + path;
}
