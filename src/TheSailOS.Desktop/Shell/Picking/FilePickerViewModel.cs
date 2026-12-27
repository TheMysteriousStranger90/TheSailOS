using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;

namespace TheSailOS.Desktop.Shell.Picking;

/// <summary>Lets the user choose a file instead of typing its path. It shows what the user may see, and only fitting files.</summary>
/// <param name="desktop">The desktop.</param>
/// <param name="isWanted">Which files fit.</param>
public sealed partial class FilePickerViewModel(DesktopViewModel desktop, Func<FileEntry, bool> isWanted) : ObservableObject
{
    private readonly TaskCompletionSource<SailPath?> _answer = new();

    /// <summary>Only the last request counts: the disk may answer late.</summary>
    private int _listRequest;
    private int _previewRequest;

    public Localizer L => desktop.L;

    /// <summary>The file, or <see langword="null"/> if the user does not want any.</summary>
    public Task<SailPath?> Answer => _answer.Task;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LocationText))]
    [NotifyCanExecuteChangedFor(nameof(GoUpCommand))]
    public partial SailPath Location { get; private set; } = desktop.Session.Account.HomeDirectory;

    public string LocationText => Location.Value;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<PickerItem> Items { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsBusy { get; private set; }

    public bool IsEmpty => Items.Count == 0 && !IsBusy && Message is null;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    public partial PickerItem? Selected { get; set; }

    /// <summary>The chosen picture in small, if it is one.</summary>
    [ObservableProperty]
    public partial Bitmap? Preview { get; private set; }

    /// <summary>Why a folder cannot be shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial string? Message { get; private set; }

    /// <param name="directory">Where to look.</param>
    public async Task ShowAsync(SailPath directory)
    {
        int request = ++_listRequest;
        IsBusy = true;
        try
        {
            IReadOnlyList<PickerItem> items = await desktop.Context.RunAsync("picker", () =>
                (IReadOnlyList<PickerItem>)[.. desktop.Context.Runtime.System.Files.List(desktop.Session.Identity, directory)
                    .Where(entry => !entry.IsHidden && (entry.IsDirectory || isWanted(entry)))
                    .Select(static entry => new PickerItem(entry))]);
            if (request == _listRequest)
            {
                (Location, Message, Items) = (directory, null, items);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (request == _listRequest)
            {
                Message = exception.Message;
            }
        }
        finally
        {
            if (request == _listRequest)
            {
                IsBusy = false;
            }
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoUp))]
    private Task GoUpAsync() => ShowAsync(Location.Parent);

    private bool CanGoUp() => !Location.IsRoot;

    [RelayCommand]
    private Task GoHomeAsync() => ShowAsync(desktop.Session.Account.HomeDirectory);

    [RelayCommand]
    public void Cancel() => Finish(null);

    /// <summary>Opens the chosen folder or takes the chosen file.</summary>
    [RelayCommand(CanExecute = nameof(CanAccept))]
    private async Task AcceptAsync()
    {
        if (Selected is { Entry.IsDirectory: true } folder)
        {
            await ShowAsync(folder.Entry.Path);
        }
        else if (Selected is { } file)
        {
            Finish(file.Entry.Path);
        }
    }

    private bool CanAccept() => Selected is not null;

    private void Finish(SailPath? path)
    {
        _previewRequest++;
        _answer.TrySetResult(path);
    }

    partial void OnSelectedChanged(PickerItem? value) => _ = ShowPreviewAsync(value);

    private async Task ShowPreviewAsync(PickerItem? item)
    {
        int request = ++_previewRequest;
        Preview = null;
        if (item is null || FileKinds.Get(item.Entry) != FileKind.Picture)
        {
            return;
        }

        try
        {
            Bitmap picture = await desktop.Context.RunAsync("picker", () => PictureLoader.Load(desktop, item.Entry.Path));
            if (request == _previewRequest)
            {
                Preview = picture;
            }
            else
            {
                picture.Dispose();
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException or NotSupportedException or OutOfMemoryException)
        {
            // Without a small picture the file can still be chosen; who uses it says what is wrong with it.
        }
    }
}
