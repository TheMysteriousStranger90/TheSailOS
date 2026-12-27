using System.IO.Compression;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Files;

namespace TheSailOS.Desktop.Tests.Apps;

public sealed class FilesViewModelTests : IDisposable
{
    private readonly LoggedInDesktop _anna = new("anna", TemporarySystem.AnnaPassword);
    private readonly FilesViewModel _files;

    public FilesViewModelTests()
    {
        _anna.Test.Volume.WriteFile("/Home/anna/b.txt", "bb");
        _anna.Test.Volume.WriteFile("/Home/anna/a.sail", "echo a long script");
        _anna.Test.Volume.WriteFile("/Home/anna/.hidden", "x");
        _anna.Test.Volume.WriteFile("/Home/anna/Documents/deep/b2.txt", "x");
        _files = _anna.Open<FilesViewModel>("files");
        WaitForIdle();
    }

    private FolderViewModel Folder => _files.Folder!;

    private string Names => string.Join(' ', Folder.Items.Select(item => item.Name));

    [Fact]
    public void Items_OfTheHomeDirectory_AreSortedAndHideDotFiles()
    {
        Assert.Equal("Documents Downloads a.sail b.txt", Names);

        Folder.SortBy(FileSort.Size);
        Assert.Equal("Documents Downloads b.txt a.sail", Names);
        Folder.SortBy(FileSort.Size);
        Assert.Equal("Documents Downloads a.sail b.txt", Names.Replace("Downloads Documents", "Documents Downloads", StringComparison.Ordinal));

        Run(Folder.ToggleHiddenAsync);
        Assert.Contains(".hidden", Names, StringComparison.Ordinal);
    }

    [Fact]
    public void Navigation_BackForwardUpAndPath_WorksAsInABrowser()
    {
        Folder.Open(Folder.Items[0]);
        WaitForIdle();
        Assert.Equal("Documents", Folder.Title);
        Folder.GoUp();
        Folder.GoUp();
        WaitForIdle();
        Assert.Equal("/Home", Folder.PathText);

        Folder.GoBack();
        Folder.GoBack();
        WaitForIdle();
        Assert.Equal("/Home/anna/Documents", Folder.PathText);
        Folder.GoForward();
        WaitForIdle();
        Assert.Equal("/Home/anna", Folder.PathText);
        Assert.True(Folder.CanGoForward);

        Folder.PathText = "~/Documents/deep";
        Folder.GoToPath();
        WaitForIdle();
        Assert.Equal("b2.txt", Names);
        Assert.False(Folder.CanGoForward);
    }

    [Fact]
    public void Open_DirectoryOfSomebodyElse_SaysSo()
    {
        Folder.GoTo(SailPath.Parse("/Home/root"));
        WaitForIdle();

        Assert.Empty(Folder.Items);
        Assert.Contains("denied", Folder.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Search_PartOfAName_FindsItBelowToo()
    {
        Folder.SearchText = "B";
        Run(Folder.SearchAsync);

        Assert.Equal("b.txt b2.txt", Names);
        Assert.Equal("/Home/anna/Documents/deep", Folder.Items[1].Detail);

        Folder.SearchText = "";
        Run(Folder.SearchAsync);
        Assert.Contains("Downloads", Names, StringComparison.Ordinal);
    }

    [Fact]
    public void Trash_DeleteRestoreAndEmpty()
    {
        Select("b.txt");
        Run(Folder.DeleteAsync);
        Assert.DoesNotContain("b.txt", Names, StringComparison.Ordinal);

        _files.Places.Single(place => place.Id == "place-trash").OpenCommand.Execute(null);
        WaitForIdle();
        Assert.Equal("b.txt", Names);
        Assert.Equal("/Home/anna", Folder.Items[0].Detail);
        Select("b.txt");
        Run(Folder.RestoreAsync);
        Assert.Empty(Folder.Items);
        Assert.Equal("bb", _anna.Test.Volume.ReadFile("/Home/anna/b.txt"));

        Folder.GoBack();
        WaitForIdle();
        Select("b.txt");
        Run(Folder.DeleteAsync);
        Folder.GoTo(null);
        WaitForIdle();
        Task emptying = Folder.EmptyTrashAsync();
        _anna.Accept();
        Wait(emptying);
        Assert.Empty(Folder.Items);
    }

    [Fact]
    public void Stick_OpenedUsedAndEjected()
    {
        using FakeStick stick = PlugIn("KINGSTON");
        File.WriteAllText(Path.Combine(stick.Directory, "photo.txt"), "sea");
        Assert.Contains(_anna.Desktop.Notifications.Items, static item => item.Text.Contains("KINGSTON is here", StringComparison.Ordinal));
        VolumeViewModel volume = Assert.Single(_files.Volumes);
        Assert.False(volume.IsOpen);

        volume.OpenCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => Folder.Location?.Value == "/Media/KINGSTON");
        WaitForIdle();
        Assert.Equal("photo.txt", Names);
        Assert.True(volume.IsOpen && volume.IsSelected);

        // A stick has no trash, so there is a question first.
        Select("photo.txt");
        Task deleting = Folder.DeleteAsync();
        Assert.True(File.Exists(Path.Combine(stick.Directory, "photo.txt")));
        _anna.Accept();
        Wait(deleting);
        Assert.False(File.Exists(Path.Combine(stick.Directory, "photo.txt")));

        volume.EjectCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => !stick.IsMounted && !volume.EjectCommand.IsRunning);
        WaitForIdle();
        Assert.Equal("/Home/anna", Folder.Location!.Value);
        Assert.False(volume.IsOpen);
        Assert.Contains(_anna.Desktop.Notifications.Items, static item => item.Text.Contains("can be taken out", StringComparison.Ordinal));
    }

    [Fact]
    public void LargeCopy_IsShownAndCanBeCancelled()
    {
        string file = _anna.Test.Volume.Directory + "/Home/anna/film.bin";
        File.WriteAllBytes(file, new byte[60_000_000]);
        Run(Folder.ReloadAsync);
        Select("film.bin");
        Folder.Copy();

        Task pasting = Folder.PasteAsync();
        LoggedInDesktop.WaitUntil(() =>
        {
            _files.Refresh();
            return _files.Transfers.Count == 1 && _files.Transfers[0].Percent > 0;
        });
        Assert.StartsWith("film.bin: ", _files.Transfers[0].Text, StringComparison.Ordinal);
        _files.Transfers[0].CancelCommand.Execute(null);
        Wait(pasting);
        _files.Refresh();

        Assert.Empty(_files.Transfers);
        Assert.Null(Folder.Message);
        Assert.DoesNotContain("film (2).bin", Names, StringComparison.Ordinal);
    }

    [Fact]
    public void Archive_Opened_ShowsItsContentsAndIsUnpacked()
    {
        using (ZipArchive archive = ZipFile.Open(_anna.Test.Volume.Directory + "/Home/anna/photos.zip", ZipArchiveMode.Create))
        {
            foreach (string name in (string[])["Sea/wave.txt", "readme.txt"])
            {
                using Stream entry = archive.CreateEntry(name).Open();
                entry.Write("x"u8);
            }
        }

        Run(Folder.ReloadAsync);
        FileItemViewModel item = Folder.Items.Single(static item => item.Name == "photos.zip");
        Assert.Equal("Archive", item.KindText);
        Folder.Open(item);
        LoggedInDesktop.WaitUntil(() => _anna.Root.Dialog is not null);
        Assert.Contains("wave.txt, readme.txt", _anna.Root.Dialog!.Text, StringComparison.Ordinal);
        _anna.Accept();

        LoggedInDesktop.WaitUntil(() => _anna.Desktop.Windows.Select(static window => window.Content).OfType<FilesViewModel>().Any(static files => files.Folder?.Location?.Name == "photos"));
        Assert.Equal("x", _anna.Test.Volume.ReadFile("/Home/anna/photos/Sea/wave.txt"));
    }

    [Fact]
    public void Stick_PulledOutWhileOpen_IsSaidAndLeft()
    {
        using FakeStick stick = PlugIn("KINGSTON");
        _files.Volumes[0].OpenCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => Folder.Location?.Value == "/Media/KINGSTON");
        _anna.Root.Refresh();

        _anna.Test.Disks.Sticks.Clear();
        _anna.Test.Context.Runtime.Volumes.Refresh();
        _anna.Root.Refresh();
        WaitForIdle();

        Assert.Empty(_files.Volumes);
        Assert.Equal("/Home/anna", Folder.Location!.Value);
        Assert.Contains(_anna.Desktop.Notifications.Items, static item => item.Text.Contains("without being ejected", StringComparison.Ordinal));
    }

    [Fact]
    public void Stick_UnknownFormat_IsShownButNotOpened()
    {
        using FakeStick stick = PlugIn("", isKnown: false);

        _files.Volumes[0].OpenCommand.Execute(null);

        LoggedInDesktop.WaitUntil(() => !_files.Volumes[0].OpenCommand.IsRunning);
        Assert.False(stick.IsMounted);
        Assert.Equal("/Home/anna", Folder.Location!.Value);
    }

    [Fact]
    public void CopyAndCut_PastedElsewhere_NeverOverwrite()
    {
        Select("b.txt");
        Folder.Copy();
        Run(Folder.PasteAsync);
        Assert.Contains("b (2).txt", Names, StringComparison.Ordinal);

        Select("b (2).txt");
        Folder.Cut();
        Folder.GoTo(SailPath.Parse("/Home/anna/Documents"));
        WaitForIdle();
        Assert.True(Folder.CanPaste);
        Run(Folder.PasteAsync);

        Assert.Equal("deep b (2).txt", Names);
        Assert.False(Folder.CanPaste);
        Assert.False(File.Exists(_anna.Test.Volume.Directory + "/Home/anna/b (2).txt"));
    }

    [Fact]
    public void NewFolderAndRename_AskForAName()
    {
        Task creating = Folder.CreateFolderAsync();
        _anna.Accept("Sea");
        Wait(creating);
        Select("Sea");
        Task renaming = Folder.RenameAsync();
        _anna.Accept("Ocean");
        Wait(renaming);
        Assert.Contains("Ocean", Names, StringComparison.Ordinal);

        Task wrong = Folder.CreateFolderAsync();
        _anna.Accept("a/b");
        Wait(wrong);
        Assert.NotNull(Folder.Message);
    }

    [Fact]
    public void Tabs_ClosingTheLast_ClosesTheWindow()
    {
        _files.AddTabCommand.Execute(null);
        Assert.Equal(2, _files.Tabs.Count);

        _files.CloseCurrentCommand.Execute(null);
        Assert.Single(_files.Tabs);
        _files.CloseCurrentCommand.Execute(null);

        Assert.Empty(_anna.Desktop.Windows);
    }

    [Fact]
    public void Open_TextFile_StartsTheEditor()
    {
        Folder.Open(Folder.Items.Single(item => item.Name == "a.sail"));

        EditorViewModel editor = _anna.Desktop.Windows.Select(window => window.Content).OfType<EditorViewModel>().Single();
        LoggedInDesktop.WaitUntil(() => editor.Document.Text == "echo a long script");
        Assert.Equal("a.sail", editor.WindowTitle);
    }

    public void Dispose() => _anna.Dispose();

    private static void Wait(Task task) => LoggedInDesktop.WaitUntil(() => task.IsCompleted);

    private void Run(Func<Task> action)
    {
        Wait(action());
        WaitForIdle();
    }

    private void WaitForIdle() => LoggedInDesktop.WaitUntil(() => !Folder.IsBusy);

    private FakeStick PlugIn(string label, bool isKnown = true)
    {
        var stick = new FakeStick(label, isKnown: isKnown);
        _anna.Test.Disks.Sticks.Add(stick);
        _anna.Test.Context.Runtime.Volumes.Refresh();
        _anna.Root.Refresh();
        return stick;
    }

    private void Select(string name)
    {
        Folder.Selection.Clear();
        Folder.Selection.Add(Folder.Items.Single(item => item.Name == name));
    }
}
