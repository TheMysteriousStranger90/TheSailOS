using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Shell.Picking;

namespace TheSailOS.Desktop.Tests.Shell;

public sealed class FilePickerTests : IDisposable
{
    private readonly LoggedInDesktop _anna = new("anna", TemporarySystem.AnnaPassword);

    public FilePickerTests()
    {
        Write("Documents/sea.png");
        Write("Documents/note.txt");
        Write("Documents/.hidden.png");
        _anna.Test.Volume.System.Files.CreateDirectory(_anna.Desktop.Session.Identity, _anna.Desktop.Session.Resolve("Documents/holiday"));
    }

    public void Dispose() => _anna.Dispose();

    [Fact]
    public async Task Choose_File_GivesItsPathAndClosesTheWindow()
    {
        Task<SailPath?> answer = Ask();
        FilePickerViewModel picker = _anna.Root.Picker!;
        Assert.False(_anna.Root.IsDesktopEnabled);
        LoggedInDesktop.WaitUntil(() => picker.Items.Count > 0);
        Assert.Equal(["holiday", "sea.png"], picker.Items.Select(item => item.Name));
        Assert.False(picker.AcceptCommand.CanExecute(null));

        picker.Selected = picker.Items[1];
        picker.AcceptCommand.Execute(null);

        LoggedInDesktop.WaitUntil(() => answer.IsCompleted);
        Assert.Equal("/Home/anna/Documents/sea.png", (await answer)?.Value);
        Assert.Null(_anna.Root.Picker);
        Assert.True(_anna.Root.IsDesktopEnabled);
    }

    [Fact]
    public void Choose_Folder_OpensItAndGoesBack()
    {
        _ = Ask();
        FilePickerViewModel picker = _anna.Root.Picker!;
        LoggedInDesktop.WaitUntil(() => picker.Items.Count > 0);

        picker.Selected = picker.Items[0];
        picker.AcceptCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => picker.LocationText.EndsWith("/holiday", StringComparison.Ordinal));
        Assert.True(picker.IsEmpty);

        picker.GoUpCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => picker.Items.Count == 2);
        Assert.Equal("/Home/anna/Documents", picker.LocationText);
    }

    /// <summary>Whoever comes after the lock must not go on with it.</summary>
    [Fact]
    public async Task Lock_WhileChoosing_CancelsIt()
    {
        Task<SailPath?> answer = Ask();

        _anna.Root.LockNow();

        LoggedInDesktop.WaitUntil(() => answer.IsCompleted);
        Assert.Null(await answer);
        Assert.Null(_anna.Root.Picker);
    }

    [Fact]
    public void Show_FolderOfSomebodyElse_SaysWhyAndStays()
    {
        _ = Ask();
        FilePickerViewModel picker = _anna.Root.Picker!;
        LoggedInDesktop.WaitUntil(() => picker.Items.Count > 0);

        _ = picker.ShowAsync(SailPath.Parse("/System"));

        LoggedInDesktop.WaitUntil(() => picker.Message is not null);
        Assert.Equal("/Home/anna/Documents", picker.LocationText);
    }

    [Fact]
    public void Editor_OpenWithoutAPath_LetsChooseAFile()
    {
        EditorViewModel editor = _anna.Open<EditorViewModel>("editor");
        editor.OpenFileCommand.Execute(null);
        FilePickerViewModel picker = _anna.Root.Picker!;
        LoggedInDesktop.WaitUntil(() => picker.Items.Count > 0);
        Assert.Equal(["holiday", "note.txt"], picker.Items.Select(item => item.Name));

        picker.Selected = picker.Items[1];
        picker.AcceptCommand.Execute(null);

        LoggedInDesktop.WaitUntil(() => editor.PathText == "/Home/anna/Documents/note.txt");
    }

    private Task<SailPath?> Ask() =>
        _anna.Root.ChooseFileAsync(directory: null, static entry => entry.Name.EndsWith(".png", StringComparison.Ordinal));

    private void Write(string name) =>
        _anna.Test.Volume.System.Files.WriteAllBytes(_anna.Desktop.Session.Identity, _anna.Desktop.Session.Resolve(name), [1, 2, 3]);
}
