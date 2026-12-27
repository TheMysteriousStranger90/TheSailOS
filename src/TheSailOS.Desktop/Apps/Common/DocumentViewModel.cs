using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Common;

/// <summary>An application with one file in it: opens, saves, and asks before something is lost.</summary>
/// <param name="desktop">The desktop.</param>
/// <param name="processName">The name of its work in the list of processes and in the log.</param>
/// <param name="maximumSize">The largest file it opens, in bytes.</param>
/// <param name="extension">Added to a name without one, or nothing.</param>
public abstract partial class DocumentViewModel(DesktopViewModel desktop, string processName, long maximumSize, string extension = "")
    : ObservableObject, IFileApp, ITitled, ICloseGuard
{
    private SailPath? _path;

    public Localizer L => desktop.L;

    /// <summary>What stands in the field for the path.</summary>
    [ObservableProperty]
    public partial string PathText { get; set; } = "";

    /// <summary>What happened last.</summary>
    [ObservableProperty]
    public partial string? Message { get; protected set; }

    [ObservableProperty]
    public partial bool IsError { get; protected set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenPathCommand))]
    [NotifyCanExecuteChangedFor(nameof(OpenFileCommand))]
    public partial bool IsBusy { get; private set; }

    public string WindowTitle => (_path?.Name ?? Texts.Untitled) + (IsChanged ? " •" : "");

    protected DesktopViewModel Desktop => desktop;

    protected AppTextSet Texts => L.Current.Apps;

    /// <summary>The file, or <see langword="null"/> before the first save.</summary>
    protected SailPath? Path => _path;

    /// <summary>Whether something is not saved.</summary>
    protected abstract bool IsChanged { get; }

    private FileService Files => desktop.Context.Runtime.System.Files;

    public void Open(SailPath path) => _ = LoadAsync(path);

    public async Task<bool> CanCloseAsync() =>
        !IsChanged || await desktop.Root.AskAsync(Texts.CloseWithoutSaving, _path?.Value ?? Texts.Untitled, Texts.DoNotSave);

    [RelayCommand]
    public async Task CreateNewAsync()
    {
        if (await CanCloseAsync())
        {
            SetPath(null);
            ShowNew();
            (Message, IsError) = (null, false);
        }
    }

    /// <summary>The button "Open": what somebody has typed, or a file to choose from.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task OpenFileAsync()
    {
        string text = PathText.Trim();
        if (text.Length > 0 && text != _path?.Value)
        {
            await OpenPathAsync();
            return;
        }

        if (await desktop.Root.ChooseFileAsync(_path?.Parent, IsWanted) is { } path && await CanCloseAsync())
        {
            await LoadAsync(path);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task OpenPathAsync()
    {
        if (Resolve() is { } path && await CanCloseAsync())
        {
            await LoadAsync(path);
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task SaveAsync()
    {
        if (Resolve() is not { } wanted)
        {
            return;
        }

        SailPath path = GetSavePath(wanted);

        (Func<byte[]> write, Action markSaved) = PrepareSave();
        bool isOther = path != _path;
        bool isTaken = isOther && await RunAsync(() => Files.FindFreeName(desktop.Session.Identity, path) != path) == true;
        if (isTaken && !await desktop.Root.AskAsync(TextSet.Format(Texts.ReplaceFile, path.Name), Texts.KeptInTimeMachine, Texts.Replace))
        {
            return;
        }

        if (await RunAsync(() =>
            {
                Files.WriteAllBytes(desktop.Session.Identity, path, write());
                return true;
            }) == true)
        {
            markSaved();
            if (isOther)
            {
                SetPath(path);
                OnRenamed(path);
            }

            Message = Texts.Saved;
            desktop.Context.Host.Log($"{processName} saved a file");
            NoteChange();
        }
    }

    /// <summary>The document or its state has changed: the title may show it.</summary>
    protected void NoteChange() => OnPropertyChanged(nameof(WindowTitle));

    /// <summary>Shows an empty document.</summary>
    protected abstract void ShowNew();

    /// <summary>Reads a file on another thread.</summary>
    /// <returns>Shows it, on the UI thread.</returns>
    /// <exception cref="InvalidDataException">This is something else.</exception>
    protected abstract Action Read(SailPath path, byte[] contents);

    /// <summary>Called on the UI thread, so that the document does not change while it is written.</summary>
    /// <returns>Makes the contents of the file on another thread, and what to do after the file was written.</returns>
    protected abstract (Func<byte[]> Write, Action MarkSaved) PrepareSave();

    /// <summary>Which files it offers when one has to be chosen.</summary>
    protected abstract bool IsWanted(FileEntry entry);

    /// <summary>Another name for a file that can be read, but not written in the same way.</summary>
    protected virtual SailPath GetSavePath(SailPath path) => path;

    /// <summary>The document was saved under another name.</summary>
    protected virtual void OnRenamed(SailPath path)
    {
    }

    private bool IsIdle() => !IsBusy;

    private void SetPath(SailPath? path)
    {
        _path = path;
        PathText = path?.Value ?? "";
        NoteChange();
    }

    private async Task LoadAsync(SailPath path)
    {
        Action? show = await RunAsync(() =>
            Files.GetEntry(desktop.Session.Identity, path).Size > maximumSize
                ? throw new IOException(TextSet.Format(Texts.FileTooLarge, ByteText.Format(maximumSize)))
                : Read(path, Files.ReadAllBytes(desktop.Session.Identity, path)));
        if (show is not null)
        {
            SetPath(path);
            show();
            NoteChange();
            desktop.Context.Host.Log($"{processName} opened a file");
        }
    }

    private SailPath? Resolve()
    {
        string text = PathText.Trim();
        try
        {
            if (text.Length > 0)
            {
                SailPath path = desktop.Session.Resolve(text);
                return extension.Length > 0 && !path.Name.Contains('.', StringComparison.Ordinal) ? path.Parent.Combine(path.Name + extension) : path;
            }

            (Message, IsError) = (Texts.NameNeeded, true);
        }
        catch (ArgumentException exception)
        {
            (Message, IsError) = (exception.Message, true);
        }

        return null;
    }

    /// <summary>Does something with the disk on another thread and shows what went wrong.</summary>
    /// <returns>The result, or the default value after an error.</returns>
    private async Task<T?> RunAsync<T>(Func<T> work)
    {
        IsBusy = true;
        (Message, IsError) = (null, false);
        try
        {
            return await desktop.Context.RunAsync(processName, work);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException)
        {
            (Message, IsError) = (exception.Message, true);
            return default;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
