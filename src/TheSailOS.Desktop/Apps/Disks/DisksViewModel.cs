using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Disks;

/// <summary>The disks, and what takes the room on the system volume.</summary>
public sealed partial class DisksViewModel : ObservableObject, IRefreshable
{
    private const int ShownDirectories = 8;

    private readonly DesktopViewModel _desktop;

    /// <summary>How much of a disk is set up, in percent, or -1.</summary>
    private int _done = -1;

    public DisksViewModel(DesktopViewModel desktop)
    {
        _desktop = desktop;
        _ = LoadAsync();
    }

    public Localizer L => _desktop.L;

    [ObservableProperty]
    public partial IReadOnlyList<DiskViewModel> Disks { get; private set; } = [];

    /// <summary>The largest directories the user may look into.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<UsageViewModel> Directories { get; private set; } = [];

    [ObservableProperty]
    public partial UsageViewModel? Volume { get; private set; }

    [ObservableProperty]
    public partial string? Message { get; private set; }

    [ObservableProperty]
    public partial bool IsError { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoadCommand))]
    public partial bool IsBusy { get; private set; }

    private Core.SystemRuntime Runtime => _desktop.Context.Runtime;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    public async Task LoadAsync()
    {
        TextSet texts = L.Current;
        await RunAsync(() =>
        {
            VolumeSpace space;
            var disks = new List<DiskViewModel>();
            lock (Runtime.System.Store.SyncRoot)
            {
                space = Runtime.Disks.GetSpace();
                foreach (DiskInfo disk in Runtime.Disks.GetDisks())
                {
                    disks.Add(new DiskViewModel(this, disk, Runtime.Disks.FindProblem(disk.Name)));
                }
            }

            return (Action)(() =>
            {
                Volume = new UsageViewModel(
                    space.Partition ?? texts.StorageMemory,
                    TextSet.Format(texts.Apps.FreeOf, ByteText.Format(space.Free), ByteText.Format(space.Total)),
                    space.Total - space.Free,
                    space.Total);
                Disks = disks;
            });
        });

        // Going through all files takes much longer than the rest.
        await RunAsync(() =>
        {
            IReadOnlyList<UsageViewModel> directories = Measure(_desktop.Session.Identity);
            return () => Directories = directories;
        });
    }

    /// <summary>Erases a disk: after its name was typed and with the permission of an administrator.</summary>
    internal async Task SetUpAsync(string name)
    {
        AppTextSet texts = L.Current.Apps;
        string? typed = await _desktop.Root.AskTextAsync(
            TextSet.Format(texts.EraseDisk, name), TextSet.Format(texts.EraseDiskHint, name), "", texts.Erase, required: name);
        if (typed != name || await _desktop.Root.ApproveAsync(TextSet.Format(texts.EraseDisk, name)) is not { } administrator)
        {
            return;
        }

        bool isDone = false, isBootable = false;
        await RunAsync(() =>
        {
            bool canStart = Runtime.SetUpDisk(administrator, name, percent => Volatile.Write(ref _done, percent));
            return () => (isDone, isBootable) = (true, canStart);
        });
        _done = -1;
        if (isDone)
        {
            _desktop.Context.Host.Log("disks set up a disk");
            await LoadAsync();
            Message = TextSet.Format(isBootable ? texts.DiskBoots : texts.DiskReady, name);
        }
    }

    /// <summary>Erases a stick after its name was typed. It belongs to whoever sits here, so no administrator is asked.</summary>
    internal async Task FormatAsync(string name, MediaFormat format)
    {
        AppTextSet texts = L.Current.Apps;
        if (await _desktop.Root.AskTextAsync(texts.StickName, texts.StickNameHint, "", texts.NextStep, mayBeEmpty: true) is not { } label
            || await _desktop.Root.AskTextAsync(
                TextSet.Format(texts.FormatStick, name), TextSet.Format(texts.FormatStickHint, name), "", texts.Erase, required: name) != name)
        {
            return;
        }

        bool isDone = false;
        await RunAsync(() =>
        {
            Runtime.Volumes.Format(_desktop.Session.Identity, name, format, label);
            return () => isDone = true;
        });
        if (isDone)
        {
            _desktop.Context.Host.Log("disks formatted a stick");
            await LoadAsync();
            Message = TextSet.Format(texts.StickReady, name);
        }
    }

    /// <summary>The work reports from another thread.</summary>
    public void Refresh()
    {
        if (IsBusy && Volatile.Read(ref _done) is >= 0 and int percent)
        {
            Message = $"{L.Current.SetupWorking} {percent} %";
        }
    }

    private bool IsIdle() => !IsBusy;

    private UsageViewModel[] Measure(Identity identity)
    {
        FileService files = Runtime.System.Files;
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach ((FileEntry entry, _) in DirectoryWalk.Enumerate(files, identity, SailPath.Root, static () => { }))
        {
            if (!entry.IsDirectory)
            {
                // Two levels, such as /Home/anna.
                string directory = "/" + string.Join('/', entry.Path.Segments.Take(Math.Min(2, entry.Path.Segments.Count - 1)));
                sizes[directory] = sizes.GetValueOrDefault(directory) + entry.Size;
            }
        }

        double total = sizes.Values.Sum();
        return [.. sizes.OrderByDescending(pair => pair.Value).Take(ShownDirectories).Select(pair => new UsageViewModel(pair.Key, "", pair.Value, total))];
    }

    /// <param name="work">Runs on another thread and returns what to do with the result on this one.</param>
    private async Task RunAsync(Func<Action> work)
    {
        IsBusy = true;
        (Message, IsError) = (null, false);
        try
        {
            (await _desktop.Context.RunAsync("disks", work))();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            (Message, IsError) = (exception.Message, true);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
