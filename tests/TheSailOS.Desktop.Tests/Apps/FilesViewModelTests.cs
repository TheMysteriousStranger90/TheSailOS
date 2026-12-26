using TheSailOS.Core.Storage;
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

    private void Select(string name)
    {
        Folder.Selection.Clear();
        Folder.Selection.Add(Folder.Items.Single(item => item.Name == name));
    }
}
