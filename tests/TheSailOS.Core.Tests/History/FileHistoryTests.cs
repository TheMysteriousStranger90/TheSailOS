using TheSailOS.Core.History;
using TheSailOS.Core.Storage;
using static TheSailOS.Core.Tests.History.HistoryVolume;

namespace TheSailOS.Core.Tests.History;

public sealed class FileHistoryTests : IDisposable
{
    private const string File = "/Home/anna/a.txt";
    private readonly HistoryVolume _volume = new();

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Write_SameContentsTwice_AreKeptOnce()
    {
        foreach (string path in new[] { File, "/Home/anna/b.txt" })
        {
            _volume.Write(path, "same");
            _volume.Write(path, "other");
            _volume.Write(path, "same");
            _volume.Write(path, "end");
        }

        Assert.Equal(2, _volume.KeptFiles().Count);
        Assert.Equal(9, _volume.History.Usage.Bytes);
    }

    [Fact]
    public void Write_NothingChanged_IsNoStep()
    {
        int step = _volume.Write(File, "one");

        Assert.Equal(step, _volume.Write(File, "one"));
    }

    [Fact]
    public void Write_AgainAndAgainInAMinute_KeepsOnlyTheFirstOnes()
    {
        for (int i = 0; i < 50; i++)
        {
            _volume.Files.WriteAllBytes(Anna, Path(File), [(byte)i]);
        }

        Assert.Equal(5, _volume.History.Steps.Count);
        _volume.Next();
        _volume.Write(File, "later");
        _volume.Machine.Undo(Anna);
        Assert.Equal([49], _volume.Store.ReadAllBytes(Path(File)));
    }

    /// <summary>An appended file keeps its past in itself, so it must not be replaced without a note.</summary>
    [Fact]
    public void Write_AfterManyAppends_IsNoted()
    {
        _volume.Write(File, "");
        for (int i = 0; i < 20; i++)
        {
            _volume.Files.Append(Anna, Path(File), "x"u8);
        }

        int step = _volume.Write(File, "new");

        Assert.Equal(new string('x', 20), _volume.ReadPast(File, step));
    }

    [Theory]
    [InlineData("/Home/anna/.history")]
    [InlineData("/Home/anna/.tasks/1.txt")]
    [InlineData("/Home/anna/cache.tmp")]
    [InlineData("/Home/anna/build/x")]
    public void Write_ExcludedFile_IsNoStep(string path)
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/build"));
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/.tasks"));
        int step = _volume.Write("/Home/anna/.timemachine", "*.tmp\nbuild\n");

        _volume.Write(path, "one");
        Assert.Equal(step, _volume.Write(path, "two"));
        _volume.Files.Delete(Anna, Path(path));
        Assert.Equal(step, _volume.Next());
    }

    [Fact]
    public void Limit_IsReached_TheOldestGoFirst()
    {
        _volume.Settings.Set("history.max-mebibytes", 1);
        for (int i = 0; i < 8; i++)
        {
            byte[] contents = new byte[300 * 1024];
            contents[0] = (byte)i;
            _volume.Files.WriteAllBytes(Anna, Path(File), contents);
            _volume.Next();
        }

        Assert.InRange(_volume.History.Usage.Bytes, 1, 1024 * 1024);
        Assert.Equal(3, _volume.KeptFiles().Count);
        Assert.Equal(3, _volume.Machine.GetVersions(Anna, Path(File)).Count);
        _volume.Reopen();
        Assert.Equal(3, _volume.Machine.GetVersions(Anna, Path(File)).Count);
        Assert.Equal(3 * 300 * 1024, _volume.History.Usage.Bytes);
        _volume.Machine.Undo(Anna);
        Assert.Equal(6, _volume.Store.ReadAllBytes(Path(File))[0]);
    }

    [Fact]
    public void Limit_SmallDisk_TakesAQuarterAtMost()
    {
        _volume.History.SetCapacity(8 * 1024 * 1024);

        Assert.Equal(2 * 1024 * 1024, _volume.History.MaximumBytes);
    }

    [Fact]
    public void Write_FileIsTooLarge_IsNotedWithoutItsContents()
    {
        _volume.Settings.Set("history.max-file-mebibytes", 1);
        _volume.Files.WriteAllBytes(Anna, Path(File), new byte[(1024 * 1024) + 1]);
        int step = _volume.Write(File, "small");

        Assert.True(Assert.Single(_volume.Machine.GetVersions(Anna, Path(File))).IsLost);
        Assert.Throws<IOException>(() => _volume.Machine.Read(Anna, Path(File), step));
        Assert.Throws<IOException>(() => _volume.Machine.Undo(Anna));
        Assert.Equal("small", _volume.Read(File));
    }

    /// <summary>What cannot be kept is not overwritten by a trip into the past.</summary>
    [Fact]
    public void Restore_CurrentFileIsTooLargeToBeKept_Fails()
    {
        _volume.Settings.Set("history.max-file-mebibytes", 1);
        _volume.Write(File, "one");
        int step = _volume.Write(File, "two");
        _volume.Files.WriteAllBytes(Anna, Path(File), new byte[(1024 * 1024) + 1]);

        Assert.Throws<IOException>(() => _volume.Machine.Restore(Anna, Path(File), step));
        Assert.Equal((1024 * 1024) + 1, _volume.Store.GetFileSize(Path(File)));
    }

    [Fact]
    public void DropExpired_OldSteps_GoExceptTheLastFifty()
    {
        for (int i = 0; i < 60; i++)
        {
            _volume.Write(File, $"{i}");
        }

        _volume.History.DropExpired();
        Assert.Equal(60, _volume.History.Steps.Count);

        _volume.Clock.Advance(TimeSpan.FromDays(31));
        _volume.History.DropExpired();
        Assert.Equal(50, _volume.History.Steps.Count);
        Assert.Equal(50, _volume.KeptFiles().Count);
    }

    [Fact]
    public void Write_DiskIsFull_OldVersionsMakeRoom()
    {
        for (int i = 0; i < 10; i++)
        {
            _volume.Write(File, new string((char)('a' + i), 10_000));
        }

        // The file, the journal and a little more have room, but not together with all that is kept.
        _volume.Store.Capacity = 110_000;
        _volume.Write("/Home/anna/b.txt", new string('z', 20_000));

        Assert.Equal(20_000, _volume.Read("/Home/anna/b.txt")!.Length);
        Assert.InRange(_volume.KeptFiles().Count, 0, 6);
        _volume.Store.Capacity = null;
        _volume.Reopen();
        foreach (FileVersion version in _volume.Machine.GetVersions(Anna, Path(File)))
        {
            Assert.Equal(10_000, _volume.ReadPast(File, version.StepId).Length);
        }
    }

    /// <summary>
    /// The power fails before each single change of the disk, with half of a write done. After the restart each file has
    /// its old or its new contents, and the history can be read and takes everything back.
    /// </summary>
    [Fact]
    public void AnyChange_PowerFailsAtAnyMoment_LosesNothing()
    {
        Action<HistoryVolume>[] changes =
        [
            volume => volume.Files.WriteAllBytes(Anna, Path(File), "two"u8),
            volume => volume.Files.Append(Anna, Path(File), "+"u8),
            volume => volume.Files.Move(Anna, Path(File), Path("/Home/anna/b.txt")),
            volume => volume.Files.Delete(Anna, Path(File)),
            volume => volume.Files.WriteAllBytes(Anna, Path("/Home/anna/c.txt"), "new"u8),
            volume => volume.Machine.Undo(Anna),
            volume => volume.History.Forget(Path("/Home/anna/other")),
        ];

        foreach ((int number, Action<HistoryVolume> change) in changes.Index())
        {
            for (int count = 0; ; count++)
            {
                using var volume = new HistoryVolume();
                volume.Write(File, "zero");
                volume.Write(File, "one");
                volume.Write("/Home/anna/other", "1");
                volume.Write("/Home/anna/other", "2");
                volume.Write(File, "last");
                volume.Store.ChangesUntilFailure = count;
                try
                {
                    change(volume);
                    break;
                }
                catch (PowerFailureException)
                {
                    volume.Reopen();
                }

                string place = $"change {number} after {count}";
                string? contents = volume.Read(File) ?? volume.Read("/Home/anna/b.txt");
                Assert.True(contents is "last" or "two" or "last+" or "one" or null, $"{place}: {contents}");
                Assert.True(contents is not null || number == 3, place);

                // Everything that was there before can be reached, and the disk takes new changes.
                volume.History.DeleteLeftovers();
                int moment = volume.History.Steps[1].Id;
                Assert.Equal("zero", volume.ReadPast(File, moment));
                volume.Write(File, "after");
                volume.Machine.Undo(Anna);
                Assert.Equal(contents, volume.Read(File) ?? volume.Read("/Home/anna/b.txt"));
                foreach (HistoryChange kept in volume.History.Steps.SelectMany(step => step.Changes).Where(kept => kept.Hash.Length > 0))
                {
                    Assert.NotEmpty(volume.History.Read(kept.Hash));
                }
            }
        }
    }

    [Fact]
    public void DeleteLeftovers_ContentsWithoutALine_AreDeleted()
    {
        _volume.Write(File, "one");
        _volume.Write(File, "two");
        string kept = Assert.Single(_volume.KeptFiles());
        global::System.IO.File.WriteAllText(kept[..^1] + "Z", "left over");

        _volume.History.DeleteLeftovers();

        Assert.Equal(kept, Assert.Single(_volume.KeptFiles()));
    }

    [Fact]
    public void Read_KeptFileIsDamaged_IsNoticed()
    {
        _volume.Write(File, "one");
        int step = _volume.Write(File, "two");
        global::System.IO.File.WriteAllText(Assert.Single(_volume.KeptFiles()), "???");

        Assert.Throws<IOException>(() => _volume.Machine.Read(Anna, Path(File), step));
        Assert.Throws<IOException>(() => _volume.Machine.Undo(Anna));
        Assert.Equal("two", _volume.Read(File));
    }
}
