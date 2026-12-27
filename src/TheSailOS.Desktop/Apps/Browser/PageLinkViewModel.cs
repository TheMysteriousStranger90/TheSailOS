using CommunityToolkit.Mvvm.Input;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>A bookmark, or a page that was seen, on the first page of the browser.</summary>
public sealed partial class PageLinkViewModel(BrowserViewModel owner, string title, Uri address, bool isBookmark)
{
    public string Title => title;

    /// <summary>The server, which says more than a long address.</summary>
    public string Server => address.Host;

    public Uri Address => address;

    public bool IsBookmark => isBookmark;

    public string Id => (isBookmark ? "bookmark-" : "visit-") + address.Host;

    [RelayCommand]
    private void Open() => owner.Tab?.Go(address);

    [RelayCommand]
    private Task RemoveAsync() => owner.RemoveBookmarkAsync(address);
}
