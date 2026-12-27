using TheSailOS.Core.History;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using static TheSailOS.Core.Tests.History.HistoryVolume;

namespace TheSailOS.Core.Tests.History;

public sealed class TimeMachineTests : IDisposable
{
    private const string File = "/Home/anna/a.txt";
    private readonly HistoryVolume _volume = new();

    public void Dispose() => _volume.Dispose();

    [Fact]
    public void Undo_ChangedFile_BringsBackEachVersionInTurn()
    {
        _volume.Write(File, "one");
        _volume.Write(File, "two");
        _volume.Write(File, "three");

        _volume.Machine.Undo(Anna);
        Assert.Equal("two", _volume.Read(File));
        _volume.Machine.Undo(Anna);
        Assert.Equal("one", _volume.Read(File));
        _volume.Machine.Undo(Anna);
        Assert.Null(_volume.Read(File));
        Assert.Null(_volume.Machine.Undo(Anna));
    }

    [Fact]
    public void Redo_AfterSeveralUndos_DoesThemAgainInTurn()
    {
        _volume.Write(File, "one");
        _volume.Write(File, "two");
        _volume.Write(File, "three");
        _volume.Machine.Undo(Anna);
        _volume.Machine.Undo(Anna);

        Assert.NotNull(_volume.Machine.Redo(Anna));
        Assert.Equal("two", _volume.Read(File));
        Assert.NotNull(_volume.Machine.Redo(Anna));
        Assert.Equal("three", _volume.Read(File));
        Assert.Null(_volume.Machine.Redo(Anna));

        _volume.Machine.Undo(Anna);
        Assert.Equal("two", _volume.Read(File));
    }

    [Fact]
    public void Redo_SomethingElseWasDoneSince_DoesNothing()
    {
        _volume.Write(File, "one");
        _volume.Machine.Undo(Anna);
        _volume.Write("/Home/anna/b.txt", "new");

        Assert.Null(_volume.Machine.Redo(Anna));
    }

    [Fact]
    public void Undo_AfterARestart_StillWorks()
    {
        _volume.Write(File, "one");
        _volume.Write(File, "two");
        _volume.Machine.Undo(Anna);
        _volume.Reopen();

        Assert.True(_volume.History.Steps[1].IsUndone);
        _volume.Machine.Redo(Anna);
        Assert.Equal("two", _volume.Read(File));
    }

    [Fact]
    public void Undo_AppendedText_ShortensTheFile()
    {
        _volume.Write(File, "one\n");
        _volume.Files.Append(Anna, Path(File), "two\n"u8);

        Assert.Empty(_volume.KeptFiles());
        _volume.Machine.Undo(Anna);

        Assert.Equal("one\n", _volume.Read(File));
    }

    [Fact]
    public void Undo_DeletedDirectory_BringsBackEverythingWithItsPermissions()
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d/e"));
        _volume.Write("/Home/anna/d/e/x.txt", "x");
        _volume.Write("/Home/anna/d/y.txt", "y");
        _volume.Files.SetOwnership(Anna, Path("/Home/anna/d/y.txt"), PermissionSet.Parse("600"));

        _volume.Files.Delete(Anna, Path("/Home/anna/d"));
        _volume.Machine.Undo(Anna);

        Assert.Equal("x", _volume.Read("/Home/anna/d/e/x.txt"));
        Assert.Equal("y", _volume.Read("/Home/anna/d/y.txt"));
        Assert.Equal(PermissionSet.Parse("600"), _volume.Catalog.Get(Path("/Home/anna/d/y.txt"), isDirectory: false).Permissions);
    }

    [Fact]
    public void Undo_MovedDirectory_PutsItBack()
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        _volume.Write("/Home/anna/d/x.txt", "x");
        _volume.Files.Move(Anna, Path("/Home/anna/d"), Path("/Home/anna/e"));

        _volume.Machine.Undo(Anna);

        Assert.Equal("x", _volume.Read("/Home/anna/d/x.txt"));
        Assert.False(_volume.Store.Exists(Path("/Home/anna/e")));
    }

    [Fact]
    public void Undo_CopiedDirectory_DeletesTheCopy()
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        _volume.Write("/Home/anna/d/x.txt", "x");
        _volume.Files.Copy(Anna, Path("/Home/anna/d"), Path("/Home/anna/e"));

        _volume.Machine.Undo(Anna);

        Assert.False(_volume.Store.Exists(Path("/Home/anna/e")));
        Assert.Equal("x", _volume.Read("/Home/anna/d/x.txt"));
    }

    [Fact]
    public void TakeBack_NewDirectoryThatWasFilledLater_KeepsIt()
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        int step = _volume.Next();
        _volume.Write("/Home/anna/d/x.txt", "x");

        _volume.Machine.TakeBack(Anna, step);

        Assert.Equal("x", _volume.Read("/Home/anna/d/x.txt"));
    }

    [Fact]
    public void Undo_TouchesOnlyTheOwnSteps()
    {
        _volume.Write(File, "one");
        _volume.Files.WriteAllBytes(Boris, Path("/Home/boris/b.txt"), "b"u8);

        _volume.Machine.Undo(Anna);

        Assert.Null(_volume.Read(File));
        Assert.Equal("b", _volume.Read("/Home/boris/b.txt"));
        Assert.Throws<ArgumentException>(() => _volume.Machine.TakeBack(Anna, _volume.History.Steps.First(step => step.User == "boris").Id));
    }

    [Fact]
    public void List_Past_ShowsWhatWasThere()
    {
        _volume.Write(File, "one");
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        int before = _volume.Write("/Home/anna/d/x.txt", "x") + 1;
        _volume.Write(File, "three");
        _volume.Files.Move(Anna, Path("/Home/anna/d"), Path("/Home/anna/e"));
        _volume.Files.Delete(Anna, Path("/Home/anna/e/x.txt"));
        _volume.Write("/Home/anna/new.txt", "new");

        IReadOnlyList<PastEntry> entries = _volume.Machine.List(Anna, Path("/Home/anna"), before);

        Assert.Equal(["/Home/anna/d", File], entries.Select(entry => entry.Path.Value));
        Assert.Equal([PastState.Gone, PastState.Changed], entries.Select(entry => entry.State));
        Assert.Equal(3, entries[1].Size);
        Assert.Equal("x", _volume.ReadPast("/Home/anna/d/x.txt", before));
        Assert.Equal(["new.txt"], _volume.Machine.List(Anna, Path("/Home/anna"), TimeMachine.Now).Select(entry => entry.Path.Name).Except(["a.txt", "e"]));
    }

    [Fact]
    public void Restore_Directory_BringsBackWhatIsGoneAndLeavesWhatIsNew()
    {
        _volume.Files.CreateDirectory(Anna, Path("/Home/anna/d"));
        _volume.Write("/Home/anna/d/a.txt", "a");
        int before = _volume.Write("/Home/anna/d/b.txt", "b") + 1;
        _volume.Write("/Home/anna/d/a.txt", "changed");
        _volume.Files.Delete(Anna, Path("/Home/anna/d/b.txt"));
        _volume.Write("/Home/anna/d/c.txt", "c");

        int count = _volume.Machine.Restore(Anna, Path("/Home/anna/d"), before);

        Assert.Equal(2, count);
        Assert.Equal("a", _volume.Read("/Home/anna/d/a.txt"));
        Assert.Equal("b", _volume.Read("/Home/anna/d/b.txt"));
        Assert.Equal("c", _volume.Read("/Home/anna/d/c.txt"));

        // Going back is a step like any other.
        _volume.Machine.Undo(Anna);
        Assert.Equal("changed", _volume.Read("/Home/anna/d/a.txt"));
        Assert.Null(_volume.Read("/Home/anna/d/b.txt"));
    }

    [Fact]
    public void Restore_TwoFilesThatHaveChangedPlaces_GivesEachItsOwnContents()
    {
        _volume.Write("/Home/anna/1", "one");
        int before = _volume.Write("/Home/anna/2", "two") + 1;
        _volume.Files.Move(Anna, Path("/Home/anna/1"), Path("/Home/anna/3"));
        _volume.Files.Move(Anna, Path("/Home/anna/2"), Path("/Home/anna/1"));
        _volume.Files.Move(Anna, Path("/Home/anna/3"), Path("/Home/anna/2"));

        _volume.Machine.Restore(Anna, Path("/Home/anna"), before);

        Assert.Equal("one", _volume.Read("/Home/anna/1"));
        Assert.Equal("two", _volume.Read("/Home/anna/2"));
    }

    [Fact]
    public void GetVersions_RenamedFile_KeepsItsPast()
    {
        _volume.Write(File, "one");
        _volume.Write(File, "three");
        _volume.Files.Move(Anna, Path(File), Path("/Home/anna/b.txt"));
        _volume.Write("/Home/anna/b.txt", "fives");
        _volume.Write(File, "somebody else");

        IReadOnlyList<FileVersion> versions = _volume.Machine.GetVersions(Anna, Path("/Home/anna/b.txt"));

        Assert.Equal([5L, 3L], versions.Select(version => version.Size));
        Assert.Equal(versions[0].Since, versions[1].Until);
        Assert.NotNull(versions[1].Since);
        Assert.Equal("one"u8, _volume.Machine.Read(Anna, versions[1]));
        Assert.True(_volume.Machine.Restore(Anna, Path("/Home/anna/b.txt"), versions[1]));
        Assert.Equal("one", _volume.Read("/Home/anna/b.txt"));
        Assert.Equal("somebody else", _volume.Read(File));
        Assert.Empty(_volume.Machine.GetVersions(Anna, Path(File)));
    }

    [Fact]
    public void GetVersions_DeletedFile_HasItsLastContents()
    {
        _volume.Write(File, "one");
        _volume.Files.Delete(Anna, Path(File));

        FileVersion version = Assert.Single(_volume.Machine.GetVersions(Anna, Path(File)));

        Assert.Equal("one", _volume.ReadPast(File, version.StepId));
    }

    /// <summary>Boris may not look into the directory of Anna, neither now nor in the past, whatever rights a file had.</summary>
    [Fact]
    public void Past_OfSomebodyElse_IsClosed()
    {
        _volume.Write(File, "secret");
        _volume.Files.SetOwnership(Anna, Path(File), PermissionSet.Parse("644"));
        int moment = _volume.Write(File, "new");
        _volume.Files.Delete(Anna, Path(File));

        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.GetVersions(Boris, Path(File)));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.Read(Boris, Path(File), moment));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.List(Boris, Path("/Home/anna"), moment));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.Restore(Boris, Path(File), moment));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.Restore(Boris, Path("/Home/anna"), moment));
        Assert.Equal(0, _volume.Machine.Restore(Boris, Path("/Home"), moment));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.Forget(Boris, Path(File)));
        Assert.Empty(_volume.Machine.GetSteps(Boris));
    }

    /// <summary>What was private stays private, even if the file was opened for everybody later.</summary>
    [Fact]
    public void Read_FileWasPrivateThen_IsDenied()
    {
        _volume.Store.CreateDirectory(Path("/Shared"));
        _volume.Catalog.Set(Path("/Shared"), new Ownership("root", Identity.UsersGroup, PermissionSet.Parse("777")), isDirectory: true);
        _volume.Write("/Shared/a.txt", "secret");
        _volume.Files.SetOwnership(Anna, Path("/Shared/a.txt"), PermissionSet.Parse("600"));
        int moment = _volume.Write("/Shared/a.txt", "public");
        _volume.Files.SetOwnership(Anna, Path("/Shared/a.txt"), PermissionSet.Parse("644"));

        Assert.Equal("public", global::System.Text.Encoding.UTF8.GetString(_volume.Files.ReadAllBytes(Boris, Path("/Shared/a.txt"))));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.Read(Boris, Path("/Shared/a.txt"), moment));
        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.GetVersions(Boris, Path("/Shared/a.txt")));
    }

    [Fact]
    public void Restore_Settings_NeedsAnAdministratorAndCanBeTakenBack()
    {
        _volume.Settings.Set("login.max-failures", 7, "root");
        int before = _volume.Next() + 1;
        _volume.Settings.Set("login.max-failures", 9, "root");
        _volume.Settings.Set("log.files", 8, "root");

        Assert.Throws<UnauthorizedAccessException>(() => _volume.Machine.RestoreSettings(Anna, before));
        Assert.Equal(2, _volume.Machine.RestoreSettings(Admin, before));
        Assert.Equal((7, 4), (_volume.Settings["login.max-failures"], _volume.Settings["log.files"]));

        _volume.Machine.Undo(Admin);
        Assert.Equal((9, 8), (_volume.Settings["login.max-failures"], _volume.Settings["log.files"]));
    }

    [Fact]
    public void System_HasNoHistory()
    {
        int steps = _volume.History.Steps.Count;
        _volume.Files.SetOwnership(Anna, Path("/Home/anna"), PermissionSet.Parse("755"));

        Assert.Equal(steps, _volume.History.Steps.Count);
        Assert.DoesNotContain(_volume.History.Steps.SelectMany(step => step.Changes), change => change.IsAboutFiles && change.Path.IsWithin(Path("/System")));
        Assert.Equal(0, _volume.Machine.Restore(Admin, Path("/System/permissions.db"), 1));
    }

    [Fact]
    public void Forget_RenamedFile_LeavesNoTraceUnderAnyName()
    {
        _volume.Write(File, "secret one");
        _volume.Write(File, "secret two");
        _volume.Files.Move(Anna, Path(File), Path("/Home/anna/b.txt"));
        _volume.Write("/Home/anna/b.txt", "harmless");
        _volume.Write("/Home/anna/other.txt", "1");
        _volume.Write("/Home/anna/other.txt", "2");

        _volume.Machine.Forget(Anna, Path("/Home/anna/b.txt"));

        string log = global::System.IO.File.ReadAllText(_volume.Directory + "/System/History/changes.log");
        Assert.DoesNotContain("a.txt", log, StringComparison.Ordinal);
        Assert.DoesNotContain("b.txt", log, StringComparison.Ordinal);
        Assert.Equal("1", global::System.IO.File.ReadAllText(Assert.Single(_volume.KeptFiles())));
        Assert.Equal("harmless", _volume.Read("/Home/anna/b.txt"));
    }

    [Fact]
    public void Read_AppendedFileWasReplacedUnnoticed_SaysThatItWasNotKept()
    {
        _volume.Write(File, "one");
        _volume.Files.Append(Anna, Path(File), "two"u8);
        int moment = _volume.Next();
        _volume.Settings.Set("history.enabled", 0);
        _volume.Write(File, "completely different");

        Assert.Throws<IOException>(() => _volume.Machine.Read(Anna, Path(File), moment));
        Assert.Throws<IOException>(() => _volume.Machine.TakeBack(Anna, moment));
        Assert.Equal("completely different", _volume.Read(File));
    }

    [Fact]
    public void Restore_HistoryIsSwitchedOff_CanBeTakenBackAnyway()
    {
        _volume.Write(File, "one");
        int moment = _volume.Write(File, "two");
        _volume.Settings.Set("history.enabled", 0);
        int count = _volume.History.Steps.Count;
        _volume.Write("/Home/anna/b.txt", "unnoticed");
        Assert.Equal(count, _volume.History.Steps.Count);

        _volume.Machine.Restore(Anna, Path(File), moment);
        Assert.Equal("one", _volume.Read(File));

        _volume.Machine.Undo(Anna);
        Assert.Equal("two", _volume.Read(File));
    }
}
