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

    public FolderViewModel? Folder => Current as FolderViewModel;

    public string? WindowTitle => Folder?.Title;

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

        OnPropertyChanged(nameof(WindowTitle));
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

            OnPropertyChanged(nameof(Folder));
            OnPropertyChanged(nameof(WindowTitle));
        }
    }
}
