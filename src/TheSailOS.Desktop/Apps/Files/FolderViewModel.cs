using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.History;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Apps.TimeTravel;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>One tab of the files: a directory, the trash, or what a search has found.</summary>
public sealed partial class FolderViewModel : ObservableObject
{
    private const int MaximumFound = 500;

    private readonly DesktopViewModel _desktop;
    private readonly Stack<SailPath?> _back = new();
    private readonly Stack<SailPath?> _forward = new();

    /// <summary>Counts the lists that were asked for. An older one that comes late is not shown.</summary>
    private int _request;

    /// <param name="desktop">The desktop.</param>
    /// <param name="location">A directory, or <see langword="null"/> for the trash.</param>
    public FolderViewModel(DesktopViewModel desktop, SailPath? location)
    {
        _desktop = desktop;
        Location = location;
        Selection.CollectionChanged += (_, _) => OnSelectionChanged();
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    public SailPath? Location { get; private set; }

    public bool IsTrash => Location is null;

    public string Title => Location is null ? Texts.Trash : Location.IsRoot ? Texts.Disk : Location.Name;

    /// <summary>What stands in the field for the path. Enter goes there.</summary>
    [ObservableProperty]
    public partial string PathText { get; set; } = "";

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    /// <summary>The list shows what was found and not a directory.</summary>
    [ObservableProperty]
    public partial bool IsSearchResult { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial IReadOnlyList<FileItemViewModel> Items { get; private set; } = [];

    public AvaloniaList<FileItemViewModel> Selection { get; } = [];

    /// <summary>What went wrong, or nothing.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEmpty))]
    public partial bool IsBusy { get; private set; }

    [ObservableProperty]
    public partial bool ShowsHidden { get; private set; }

    [ObservableProperty]
    public partial FileSort Sort { get; private set; }

    [ObservableProperty]
    public partial bool IsDescending { get; private set; }

    public bool IsEmpty => Items.Count == 0 && !IsBusy;

    public bool CanGoBack => _back.Count > 0;

    public bool CanGoForward => _forward.Count > 0;

    public bool CanGoUp => Location is { IsRoot: false };

    public bool HasSelection => Selection.Count > 0;

    public bool HasOneSelected => Selection.Count == 1 && !IsTrash;

    public bool CanPaste => !IsTrash && _desktop.CopiedFiles is not null;

    /// <summary>About the selection, or the number of files.</summary>
    public string StatusText => Selection switch
    {
        [var only] => $"{only.Name}   {only.SizeText}   {only.Entry.Ownership.Owner}:{only.Entry.Ownership.Group}   {only.Entry.Ownership.Permissions.ToString()}",
        [] => TextSet.Format(Texts.ItemCount, Items.Count),
        _ => TextSet.Format(Texts.SelectedCount, Selection.Count, ByteText.Format(Selection.Sum(item => item.Entry.Size))),
    };

    private AppTextSet Texts => L.Current.Apps;

    private FileService Files => _desktop.Context.Runtime.System.Files;

    private TrashBin Trash => _desktop.Context.Runtime.Trash;

    /// <summary>Goes to another place and remembers this one.</summary>
    public void GoTo(SailPath? location)
    {
        _back.Push(Location);
        _forward.Clear();
        Show(location);
    }

    public void Open(FileItemViewModel item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Trash is not null)
        {
            // It has to be brought back first.
            return;
        }

        if (item.Entry.IsDirectory)
        {
            GoTo(item.Entry.Path);
        }
        else
        {
            _desktop.OpenFile(item.Entry);
        }
    }

    [RelayCommand]
    public void OpenSelected()
    {
        if (Selection.Count == 1)
        {
            Open(Selection[0]);
        }
    }

    [RelayCommand]
    public void GoBack()
    {
        if (_back.TryPop(out SailPath? location))
        {
            _forward.Push(Location);
            Show(location);
        }
    }

    [RelayCommand]
    public void GoForward()
    {
        if (_forward.TryPop(out SailPath? location))
        {
            _back.Push(Location);
            Show(location);
        }
    }

    [RelayCommand]
    public void GoUp()
    {
        if (Location is { IsRoot: false } location)
        {
            GoTo(location.Parent);
        }
    }

    /// <summary>Enter in the field for the path.</summary>
    [RelayCommand]
    public void GoToPath()
    {
        try
        {
            GoTo(_desktop.Session.Resolve(PathText.Trim() is { Length: > 0 } text ? text : "~"));
        }
        catch (ArgumentException exception)
        {
            Message = exception.Message;
        }
    }

    [RelayCommand]
    public Task ReloadAsync() => IsSearchResult ? SearchAsync() : LoadAsync();

    /// <summary>Finds names in this directory and everything below it.</summary>
    [RelayCommand]
    public Task SearchAsync()
    {
        string wanted = SearchText.Trim();
        if (wanted.Length == 0)
        {
            IsSearchResult = false;
            return LoadAsync();
        }

        SailPath start = Location ?? _desktop.Session.Account.HomeDirectory;
        IsSearchResult = true;
        int request = _request + 1;
        return FillAsync(() =>
        {
            var found = new List<FileItemViewModel>();
            foreach ((FileEntry entry, _) in DirectoryWalk.Enumerate(Files, _desktop.Session.Identity, start, ThrowIfOld))
            {
                if (entry.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase) && (ShowsHidden || !entry.IsHidden))
                {
                    found.Add(CreateItem(entry, entry.Path.Parent.Value));
                    if (found.Count == MaximumFound)
                    {
                        break;
                    }
                }
            }

            return found;
        });

        void ThrowIfOld()
        {
            if (Volatile.Read(ref _request) != request)
            {
                throw new OperationCanceledException();
            }
        }
    }

    [RelayCommand]
    public void SortBy(FileSort sort)
    {
        IsDescending = sort == Sort && !IsDescending;
        Sort = sort;
        Items = Order(Items);
    }

    [RelayCommand]
    public Task ToggleHiddenAsync()
    {
        ShowsHidden = !ShowsHidden;
        return ReloadAsync();
    }

    [RelayCommand]
    public async Task CreateFolderAsync()
    {
        if (Location is { } location
            && await _desktop.Root.AskTextAsync(Texts.NewFolder, "", Texts.NewFolderName, L.Current.Settings.Create) is { } name)
        {
            await ChangeAsync(() => Files.CreateDirectory(_desktop.Session.Identity, location.Combine(name)));
        }
    }

    [RelayCommand]
    public async Task CreateFileAsync()
    {
        if (Location is { } location
            && await _desktop.Root.AskTextAsync(Texts.NewFile, "", Texts.NewFileName, L.Current.Settings.Create) is { } name)
        {
            await ChangeAsync(() =>
            {
                SailPath path = location.Combine(name);
                if (Files.FindFreeName(_desktop.Session.Identity, path) != path)
                {
                    throw new IOException($"{path} already exists.");
                }

                Files.WriteAllBytes(_desktop.Session.Identity, path, []);
            });
        }
    }

    [RelayCommand]
    public async Task RenameAsync()
    {
        if (HasOneSelected && Selection[0].Entry is { } entry
            && await _desktop.Root.AskTextAsync(Texts.Rename, "", entry.Name, Texts.Rename) is { } name && name != entry.Name)
        {
            await ChangeAsync(() => Files.Move(_desktop.Session.Identity, entry.Path, entry.Path.Parent.Combine(name)));
        }
    }

    [RelayCommand]
    public void Copy() => Remember(isCut: false);

    [RelayCommand]
    public void Cut() => Remember(isCut: true);

    [RelayCommand]
    public async Task PasteAsync()
    {
        if (Location is not { } target || _desktop.CopiedFiles is not { } copied)
        {
            return;
        }

        if (copied.IsCut)
        {
            _desktop.CopiedFiles = null;
        }

        await ChangeAsync(() =>
        {
            foreach (SailPath path in copied.Paths)
            {
                if (copied.IsCut && path.Parent == target)
                {
                    continue;
                }

                SailPath place = Files.FindFreeName(_desktop.Session.Identity, target.Combine(path.Name));
                if (copied.IsCut)
                {
                    _desktop.Context.Runtime.System.Transfers.Move(_desktop.Session.Identity, path, place, RequireSession);
                }
                else
                {
                    _desktop.Context.Runtime.System.Transfers.Copy(_desktop.Session.Identity, path, place, RequireSession);
                }
            }
        });
    }

    /// <summary>Into the trash. What is already there is deleted for good, after a question.</summary>
    [RelayCommand]
    public async Task DeleteAsync()
    {
        FileItemViewModel[] items = [.. Selection];
        if (items.Length == 0)
        {
            return;
        }

        if (IsTrash)
        {
            if (await _desktop.Root.AskAsync(TextSet.Format(Texts.DeleteForGood, items.Length), Texts.KeptInTimeMachine, L.Current.Settings.Delete))
            {
                await ChangeAsync(() => Array.ForEach(items, item => Trash.Delete(_desktop.Session, item.Trash!)));
            }

            return;
        }

        if (items.Any(static item => TrashBin.IsTooFar(item.Entry.Path)))
        {
            if (await _desktop.Root.AskAsync(TextSet.Format(Texts.DeleteForGood, items.Length), Texts.NoTrashThere, L.Current.Settings.Delete))
            {
                await ChangeAsync(() => Array.ForEach(items, item => Files.Delete(_desktop.Session.Identity, item.Entry.Path)));
            }

            return;
        }

        await ChangeAsync(() =>
        {
            foreach (FileItemViewModel item in items)
            {
                Trash.Add(_desktop.Session, item.Entry.Path);
            }
        });
    }

    [RelayCommand]
    public Task RestoreAsync()
    {
        TrashItem[] items = [.. Selection.Select(item => item.Trash).OfType<TrashItem>()];
        return ChangeAsync(() => Array.ForEach(items, item => Trash.Restore(_desktop.Session, item)));
    }

    [RelayCommand]
    public async Task EmptyTrashAsync()
    {
        if (await _desktop.Root.AskAsync(Texts.EmptyTrashQuestion, Texts.KeptInTimeMachine, Texts.EmptyTrash))
        {
            await ChangeAsync(() => Trash.Empty(_desktop.Session));
        }
    }

    [RelayCommand]
    public void EditSelected()
    {
        if (HasOneSelected && !Selection[0].Entry.IsDirectory)
        {
            _desktop.OpenWith("editor", Selection[0].Entry.Path);
        }
    }

    /// <summary>What the chosen file or directory was before, or the directory that is shown.</summary>
    [RelayCommand]
    public void ShowVersions()
    {
        if (HasOneSelected)
        {
            _desktop.OpenWith("timemachine", Selection[0].Entry.Path);
        }
        else if (Location is { } location)
        {
            _desktop.OpenWith("timemachine", location);
        }
    }

    /// <summary>Takes back the last thing that was done with files, here or anywhere else.</summary>
    [RelayCommand]
    public Task UndoAsync() => TravelAsync(UndoFiles, Texts.TakenBack);

    [RelayCommand]
    public Task RedoAsync() => TravelAsync(machine => machine.Redo(_desktop.Session.Identity), Texts.DoneAgain);

    [RelayCommand]
    public void OpenTerminal()
    {
        if (Location is { } location)
        {
            _desktop.OpenWith("terminal", location);
        }
    }

    /// <summary>The language or the clipboard has changed.</summary>
    public void Refresh()
    {
        OnPropertyChanged(nameof(CanPaste));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(Title));
    }

    private void Show(SailPath? location)
    {
        Location = location;
        SearchText = "";
        IsSearchResult = false;
        OnPropertyChanged(nameof(Location));
        OnPropertyChanged(nameof(IsTrash));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(CanGoUp));
        _ = LoadAsync();
    }

    private Task LoadAsync()
    {
        SailPath? location = Location;
        PathText = location?.Value ?? "";
        bool showsHidden = ShowsHidden;
        return FillAsync(() => location is null
            ? [.. Trash.List(_desktop.Session).Select(CreateTrashItem)]
            : [.. Files.List(_desktop.Session.Identity, location).Where(entry => showsHidden || !entry.IsHidden).Select(entry => CreateItem(entry, ""))]);
    }

    private FileItemViewModel CreateItem(FileEntry entry, string detail) => new(entry, entry.Name, detail, Texts.KindNames[(int)FileKinds.Get(entry)]);

    private FileItemViewModel CreateTrashItem(TrashItem item) =>
        new(item.Entry, item.Origin.Name, item.Origin.Parent.Value, item.Deleted.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), item);

    /// <summary>Reads a list on another thread and shows it, unless another one was asked for meanwhile.</summary>
    private async Task FillAsync(Func<IReadOnlyList<FileItemViewModel>> read)
    {
        int request = Interlocked.Increment(ref _request);
        IsBusy = true;
        Message = null;
        IReadOnlyList<FileItemViewModel> items = [];
        string? problem = null;
        try
        {
            items = await _desktop.Context.RunAsync("files", read);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            problem = exception.Message;
        }

        if (request == _request)
        {
            Selection.Clear();
            Items = Order(items);
            Message = problem;
            IsBusy = false;
            OnSelectionChanged();
        }
    }

    /// <summary>Changes files on another thread and shows the directory again.</summary>
    private async Task ChangeAsync(Action change)
    {
        string? problem = null;
        IsBusy = true;
        try
        {
            await _desktop.Context.RunAsync("files", () =>
            {
                change();
                return true;
            });
        }
        catch (OperationCanceledException)
        {
            // The user has cancelled a copy, and nothing of it is left.
        }
        catch (Exception exception) when (IsExpected(exception))
        {
            problem = exception.Message;
        }

        await ReloadAsync();
        Message = problem ?? Message;
    }

    /// <summary>
    /// Nobody in this window thinks of a text that was saved or of a setting. And a new file into which somebody has
    /// written since must not disappear.
    /// </summary>
    private HistoryStep? UndoFiles(TimeMachine machine)
    {
        HashSet<string> written =
        [
            .. machine.GetSteps(_desktop.Session.Identity).SelectMany(step => step.Changes)
                .Where(change => change.Kind is ChangeKind.Write or ChangeKind.Append).Select(change => change.Subject),
        ];
        return machine.Undo(_desktop.Session.Identity, step => StepSummary.Create(step) switch
        {
            { Action: StepAction.Write or StepAction.Setting or StepAction.Preferences } => false,
            { Action: StepAction.Create, Subject: var subject } => !written.Contains(subject),
            _ => true,
        });
    }

    private async Task TravelAsync(Func<TimeMachine, HistoryStep?> travel, string done)
    {
        HistoryStep? step = null;
        await ChangeAsync(() => step = travel(_desktop.Context.Runtime.System.TimeMachine));
        if (Message is null)
        {
            _desktop.Context.Host.Log("files went back in time");
            _desktop.Notifications.Add(step is null ? Texts.NothingToUndo : TextSet.Format(done, StepDescription.Create(step, Texts, static path => path)));
        }
    }

    /// <summary>Who logs out does not leave a copy behind that goes on for minutes.</summary>
    private void RequireSession(FileTransfer transfer)
    {
        if (!_desktop.Session.IsActive)
        {
            transfer.Cancel();
        }
    }

    private static bool IsExpected(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException;

    private IReadOnlyList<FileItemViewModel> Order(IReadOnlyList<FileItemViewModel> items)
    {
        if (IsTrash && Sort == FileSort.Name && !IsDescending)
        {
            // What was deleted last is wanted first.
            return items;
        }

        IEnumerable<FileItemViewModel> sorted = Sort switch
        {
            FileSort.Size => items.OrderBy(item => item.Entry.Size).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            FileSort.Kind => items.OrderBy(item => item.KindText, StringComparer.OrdinalIgnoreCase).ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
            _ => items.OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase),
        };
        return [.. (IsDescending ? sorted.Reverse() : sorted).OrderByDescending(item => item.Entry.IsDirectory)];
    }

    private void Remember(bool isCut)
    {
        if (!IsTrash && Selection.Count > 0)
        {
            _desktop.CopiedFiles = new FileClipboard([.. Selection.Select(item => item.Entry.Path)], isCut);
            Refresh();
        }
    }

    private void OnSelectionChanged()
    {
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasOneSelected));
        OnPropertyChanged(nameof(StatusText));
    }
}
