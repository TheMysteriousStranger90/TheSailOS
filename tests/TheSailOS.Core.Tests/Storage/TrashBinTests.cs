using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Storage;

public sealed class TrashBinTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("anna");

    private TrashBin Trash => _shell.Runtime.Trash;

    private ShellSession Anna => _shell.Session!;

    [Fact]
    public void Add_FileAndDirectory_CanBeRestored()
    {
        _shell.Volume.WriteFile("/Home/anna/a.txt", "one");
        _shell.Volume.WriteFile("/Home/anna/deep/b.txt", "two");

        Trash.Add(Anna, Anna.Resolve("a.txt"));
        Trash.Add(Anna, Anna.Resolve("deep"));

        IReadOnlyList<TrashItem> items = Trash.List(Anna);
        Assert.Equal(["/Home/anna/deep", "/Home/anna/a.txt"], items.Select(item => item.Origin.Value));
        Assert.True(items[0].Entry.IsDirectory);
        Assert.Equal(ExitCode.Failure, _shell.Execute("test -e a.txt"));

        Assert.Equal("/Home/anna/deep", Trash.Restore(Anna, items[0]).Value);
        Assert.Equal("two", _shell.Volume.ReadFile("/Home/anna/deep/b.txt"));
        Assert.Equal("a.txt", Assert.Single(Trash.List(Anna)).Origin.Name);
    }

    [Fact]
    public void Restore_NameIsTaken_GetsAnotherOne()
    {
        _shell.Volume.WriteFile("/Home/anna/a.txt", "old");
        Trash.Add(Anna, Anna.Resolve("a.txt"));
        _shell.Volume.WriteFile("/Home/anna/a.txt", "new");

        SailPath place = Trash.Restore(Anna, Trash.List(Anna)[0]);

        Assert.Equal("/Home/anna/a (2).txt", place.Value);
        Assert.Equal("old", _shell.Volume.ReadFile("/Home/anna/a (2).txt"));
        Assert.Equal("new", _shell.Volume.ReadFile("/Home/anna/a.txt"));
    }

    [Fact]
    public void Add_WithoutTheRight_ChangesNothing()
    {
        _shell.Volume.WriteFile("/Home/root/a.txt", "x");

        Assert.Throws<UnauthorizedAccessException>(() => Trash.Add(Anna, SailPath.Parse("/Home/root/a.txt")));
        Assert.Throws<UnauthorizedAccessException>(() => Trash.Add(Anna, SailPath.Parse("/System")));
        Assert.Empty(Trash.List(Anna));
        Assert.Empty(Trash.List(new ShellSession(_shell.System.Users, "root")));
    }

    [Fact]
    public void List_DamagedIndex_LeavesOutWhatMakesNoSense()
    {
        _shell.Volume.WriteFile("/Home/anna/a.txt", "one");
        Trash.Add(Anna, Anna.Resolve("a.txt"));
        string index = _shell.Volume.ReadFile("/Home/anna/.trash/index");
        _shell.Volume.WriteFile("/Home/anna/.trash/index", "nonsense\n7\t2026-01-01 00:00\t/x\n" + index + "1\tnever\t/y\n");

        Assert.Equal("/Home/anna/a.txt", Assert.Single(Trash.List(Anna)).Origin.Value);
    }

    [Fact]
    public void Command_ListsRestoresAndEmpties()
    {
        _shell.Execute("write a.txt one; write b.txt two; trash a.txt b.txt");
        _shell.Execute("trash -l");
        Assert.Contains("  2  ", _shell.Output, StringComparison.Ordinal);

        Assert.Equal(ExitCode.Success, _shell.Execute("trash -r 1; read a.txt"));
        Assert.Contains("one", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.Execute("trash -r 1"));

        Assert.Equal(ExitCode.Failure, _shell.Execute("trash -e", "no"));
        Assert.Single(Trash.List(Anna));
        Assert.Equal(ExitCode.Success, _shell.Execute("trash -e", "yes"));
        Assert.Empty(Trash.List(Anna));
    }

    public void Dispose() => _shell.Dispose();
}
