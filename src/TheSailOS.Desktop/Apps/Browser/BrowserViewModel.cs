using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>A browser: pages with their styles, pictures, forms and scripts.</summary>
public sealed partial class BrowserViewModel : TabbedViewModel, ITitled, IDisposable
{
    private const int ShownVisits = 12;

    private readonly HashSet<Uri> _bookmarked = [];

    public BrowserViewModel(DesktopViewModel desktop)
        : base(desktop)
    {
        AddTab();
        _ = LoadListsAsync();
    }

    public BrowserTabViewModel? Tab => Current as BrowserTabViewModel;

    public string? WindowTitle => Tab?.Title;

    public ObservableCollection<PageLinkViewModel> Bookmarks { get; } = [];

    /// <summary>The pages seen last.</summary>
    public ObservableCollection<PageLinkViewModel> Visits { get; } = [];

    [ObservableProperty]
    public partial bool HasBookmarks { get; private set; }

    [ObservableProperty]
    public partial bool HasVisits { get; private set; }

    /// <summary>Whether new pages come into the list.</summary>
    public bool KeepsVisits
    {
        get => Desktop.Preferences.KeepsVisits;
        set
        {
            Desktop.Change(Desktop.Preferences with { KeepsVisits = value });
            OnPropertyChanged();
        }
    }

    /// <summary>Whether cookies are there again after the next login.</summary>
    public bool KeepsCookies
    {
        get => Desktop.Preferences.KeepsCookies;
        set
        {
            Desktop.Change(Desktop.Preferences with { KeepsCookies = value });
            OnPropertyChanged();
        }
    }

    /// <summary>Whether pages may run scripts. A page that is open already stays as it is.</summary>
    public bool RunsScripts
    {
        get => Desktop.Preferences.RunsScripts;
        set
        {
            Desktop.Change(Desktop.Preferences with { RunsScripts = value });
            OnPropertyChanged();
        }
    }

    internal DesktopViewModel Shell => Desktop;

    /// <summary>What servers are told about the languages of the user.</summary>
    internal string Languages => Desktop.Preferences.Language switch
    {
        InterfaceLanguage.Russian => "ru,en;q=0.7",
        InterfaceLanguage.Italian => "it,en;q=0.7",
        _ => "en",
    };

    internal bool IsBookmarked(Uri address) => _bookmarked.Contains(address);

    /// <summary>Shows a page in a new tab, or in this one if there is no more room.</summary>
    internal void OpenInNewTab(Uri address)
    {
        if (HasRoom)
        {
            AddTab();
        }

        Tab?.Go(address);
    }

    internal Task AddBookmarkAsync(string title, Uri address) => ChangeListsAsync(() => Desktop.Context.Runtime.Bookmarks.Change(
        Desktop.Session, all => [.. all.Where(bookmark => bookmark.Address != address), new Bookmark(title.Length > 0 ? title : address.Host, address)]));

    internal Task RemoveBookmarkAsync(Uri address) =>
        ChangeListsAsync(() => Desktop.Context.Runtime.Bookmarks.Change(Desktop.Session, all => all.Where(bookmark => bookmark.Address != address)));

    internal Task NoteVisitAsync(string title, Uri address) => KeepsVisits
        ? ChangeListsAsync(() => Desktop.Context.Runtime.Visits.Add(Desktop.Session, title, address))
        : Task.CompletedTask;

    [RelayCommand]
    public Task ClearVisitsAsync() => ChangeListsAsync(() => Desktop.Context.Runtime.Visits.Clear(Desktop.Session));

    [RelayCommand]
    public async Task ClearCookiesAsync()
    {
        try
        {
            await Desktop.Context.RunAsync("browser", () =>
            {
                Desktop.Web.Load();
                Desktop.Web.Clear();
                return true;
            });
            Desktop.Notifications.Add(L.Current.Apps.CookiesCleared);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Desktop.Notifications.Add(TextSet.Format(L.Current.Apps.NotSavedYet, exception.Message), isImportant: true);
        }
    }

    /// <summary>Writes new cookies to the disk. If that fails, they are kept in memory and tried again with the next page.</summary>
    internal async Task SaveCookiesAsync()
    {
        try
        {
            bool keeps = KeepsCookies;
            await Desktop.Context.RunAsync("browser", () =>
            {
                Desktop.Web.Save(keeps);
                return true;
            });
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Desktop.Context.Host.Log($"browser cookies not saved {exception.GetType().Name}");
        }
    }

    public void Dispose()
    {
        _ = SaveCookiesAsync();
        foreach (TabHeader tab in Tabs)
        {
            (tab.Content as IDisposable)?.Dispose();
        }
    }

    internal void RefreshTitle()
    {
        RefreshTabs();
        OnPropertyChanged(nameof(WindowTitle));
    }

    protected override void AddTab()
    {
        var tab = new BrowserTabViewModel(this);
        Add(tab, () => tab.Title);
    }

    protected override void OnRemoved(object content) => (content as IDisposable)?.Dispose();

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(Current))
        {
            OnPropertyChanged(nameof(Tab));
            OnPropertyChanged(nameof(WindowTitle));
        }
    }

    private Task LoadListsAsync() => ChangeListsAsync(static () => { });

    /// <summary>Changes one of the lists on the disk and shows both as they are then.</summary>
    private async Task ChangeListsAsync(Action change)
    {
        try
        {
            (IReadOnlyList<Bookmark> bookmarks, IReadOnlyList<PageVisit> visits) = await Desktop.Context.RunAsync("browser", () =>
            {
                change();
                return (Desktop.Context.Runtime.Bookmarks.Load(Desktop.Session), Desktop.Context.Runtime.Visits.Load(Desktop.Session));
            });
            _bookmarked.Clear();
            Bookmarks.Clear();
            foreach (Bookmark bookmark in bookmarks)
            {
                _bookmarked.Add(bookmark.Address);
                Bookmarks.Add(new PageLinkViewModel(this, bookmark.Title, bookmark.Address, isBookmark: true));
            }

            Visits.Clear();
            foreach (PageVisit visit in visits.Where(visit => !_bookmarked.Contains(visit.Address)).Take(ShownVisits))
            {
                Visits.Add(new PageLinkViewModel(this, visit.Title.Length > 0 ? visit.Title : visit.Address.Host, visit.Address, isBookmark: false));
            }

            HasBookmarks = Bookmarks.Count > 0;
            HasVisits = Visits.Count > 0;
            foreach (TabHeader tab in Tabs)
            {
                (tab.Content as BrowserTabViewModel)?.RefreshBookmark();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Desktop.Notifications.Add(TextSet.Format(L.Current.Apps.NotSavedYet, exception.Message), isImportant: true);
        }
    }

    /// <summary>The folder for downloads, which is made if it is not there.</summary>
    internal static SailPath GetDownloadFolder(DesktopViewModel desktop)
    {
        SailPath folder = desktop.Session.Account.HomeDirectory.Combine("Downloads");
        FileService files = desktop.Context.Runtime.System.Files;
        if (!files.List(desktop.Session.Identity, folder.Parent).Any(entry => entry.Path == folder))
        {
            files.CreateDirectory(desktop.Session.Identity, folder);
        }

        return folder;
    }
}
