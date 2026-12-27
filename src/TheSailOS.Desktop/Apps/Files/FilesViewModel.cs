using System.Collections.ObjectModel;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Files;

/// <summary>The files of the volume, in tabs.</summary>
public sealed class FilesViewModel : TabbedViewModel, IFileApp, ITitled, IRefreshable
{
    public FilesViewModel(DesktopViewModel desktop)
        : base(desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);

        SailPath home = desktop.Session.Account.HomeDirectory;
        Places =
        [
            new(this, "place-home", "Home", () => Texts.Home, home),
            new(this, "place-documents", "Document", () => Texts.Documents, home.Combine("Documents")),
            new(this, "place-downloads", "Download", () => Texts.Downloads, home.Combine("Downloads")),
            new(this, "place-disk", "Disk", () => Texts.Disk, SailPath.Root),
            new(this, "place-trash", "Trash", () => Texts.Trash, null),
        ];
        AddTab();
    }

    public IReadOnlyList<PlaceViewModel> Places { get; }

    /// <summary>The sticks and discs in the machine.</summary>
    public ObservableCollection<VolumeViewModel> Volumes { get; } = [];

    /// <summary>The large copies of this user, whatever has started them.</summary>
    public ObservableCollection<TransferViewModel> Transfers { get; } = [];

    public FolderViewModel? Folder => Current as FolderViewModel;

    public string? WindowTitle => Folder?.Title;

    internal Identity Identity => Desktop.Session.Identity;

    private AppTextSet Texts => L.Current.Apps;

    public void Open(SailPath path) => Folder?.GoTo(path);

    public void Refresh()
    {
        RefreshTabs();
        Folder?.Refresh();
        foreach (PlaceViewModel place in Places)
        {
            place.Refresh();
        }

        ShowVolumes();
        ShowTransfers();
        OnPropertyChanged(nameof(WindowTitle));
    }

    /// <summary>Does something with a stick on another thread, because that may take a while, and tells what went wrong.</summary>
    internal async Task<VolumeEntry?> UseVolumeAsync(Func<VolumeManager, VolumeEntry> use, AppTextSet texts, VolumeEntry entry)
    {
        if (!entry.IsReadable)
        {
            Desktop.Notifications.Add(TextSet.Format(texts.VolumeUnknown, entry.Name));
            return null;
        }

        try
        {
            return await Desktop.Context.RunAsync("volumes", () => use(Desktop.Context.Runtime.Volumes));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Desktop.Notifications.Add(exception.Message, isImportant: true);
            return null;
        }
        finally
        {
            ShowVolumes();
        }
    }

    internal void Tell(string message) => Desktop.Notifications.Add(message);

    /// <summary>No tab stays in a directory that is going away.</summary>
    internal void Leave(SailPath directory)
    {
        foreach (FolderViewModel folder in Tabs.Select(static tab => tab.Content).OfType<FolderViewModel>())
        {
            if (folder.Location is { } location && location.IsWithin(directory))
            {
                folder.GoTo(Desktop.Session.Account.HomeDirectory);
            }
        }
    }

    private void ShowTransfers()
    {
        FileTransfer[] running = [.. Desktop.Context.Runtime.System.Transfers.Running.Where(transfer => Identity.Is(transfer.UserName))];
        for (int i = Transfers.Count - 1; i >= 0; i--)
        {
            if (!running.Contains(Transfers[i].Transfer))
            {
                Transfers.RemoveAt(i);
            }
        }

        foreach (FileTransfer transfer in running.Except(Transfers.Select(static shown => shown.Transfer)).ToArray())
        {
            Transfers.Add(new TransferViewModel(transfer, L));
        }

        foreach (TransferViewModel shown in Transfers)
        {
            shown.Refresh();
        }
    }

    private void ShowVolumes()
    {
        IReadOnlyList<VolumeEntry> entries = Desktop.Context.Runtime.Volumes.Entries;
        for (int i = Volumes.Count - 1; i >= 0 && i < Volumes.Count; i--)
        {
            if (!entries.Any(entry => ReferenceEquals(entry.Media.Handle, Volumes[i].Entry.Media.Handle)))
            {
                // Leaving shows the volumes again, so this one has to be gone by then.
                SailPath directory = Volumes[i].Entry.Path;
                Volumes.RemoveAt(i);
                Leave(directory);
            }
        }

        foreach (VolumeEntry entry in entries)
        {
            if (Volumes.FirstOrDefault(volume => ReferenceEquals(volume.Entry.Media.Handle, entry.Media.Handle)) is { } shown)
            {
                shown.Update(entry);
            }
            else
            {
                Volumes.Add(new VolumeViewModel(this, entry));
            }
        }
    }

    protected override void AddTab()
    {
        var folder = new FolderViewModel(Desktop, Folder?.Location ?? Desktop.Session.Account.HomeDirectory);
        folder.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(FolderViewModel.Location))
            {
                Refresh();
            }
        };
        Add(folder, () => folder.Title);
        Refresh();
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(Current))
        {
            // Not while the constructor still runs.
            foreach (PlaceViewModel place in Places ?? [])
            {
                place.Refresh();
            }

            foreach (VolumeViewModel volume in Volumes ?? [])
            {
                volume.Update(volume.Entry);
            }

            OnPropertyChanged(nameof(Folder));
            OnPropertyChanged(nameof(WindowTitle));
        }
    }
}
