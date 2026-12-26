using Avalonia;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Network.Web;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>One page of the browser with the ones before and after it.</summary>
public sealed partial class BrowserTabViewModel(BrowserViewModel owner) : ObservableObject, IDisposable
{
    private const int MaximumPictures = 60;

    /// <summary>All pictures of a page together. Each pixel needs four bytes.</summary>
    private const long MaximumPixels = 8_000_000;
    private const int PicturesAtOnce = 6;
    private const long PictureInterval = 1500;
    private const int KeptPages = 4;

    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, Bitmap> _pictures = [];
    private readonly Dictionary<string, (int Width, int Height)> _pictureSizes = [];
    private int _index = -1;
    private WebPage? _page;

    /// <summary>The page that <see cref="Layout"/> belongs to: the one before, until the new one is ready.</summary>
    private WebPage? _shownPage;
    private CancellationTokenSource? _loading;
    private double _width;
    private double _place;
    private bool _isLaying;
    private bool _hasToLayAgain;
    private int _match;

    /// <summary>The layout or a picture is another one.</summary>
    public event Action? PageChanged;

    /// <summary>The page should be scrolled to a height.</summary>
    public event Action<double>? ScrollRequested;

    public Localizer L => owner.L;

    public BrowserViewModel Owner => owner;

    /// <summary>What stands in the field for the address.</summary>
    [ObservableProperty]
    public partial string AddressText { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReloadCommand))]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    [NotifyPropertyChangedFor(nameof(ReloadIcon))]
    public partial bool IsLoading { get; private set; }

    /// <summary>Why the page is not there.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPage))]
    [NotifyPropertyChangedFor(nameof(IsStart))]
    public partial string? Error { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPage))]
    [NotifyPropertyChangedFor(nameof(IsStart))]
    public partial PageLayout? Layout { get; private set; }

    /// <summary>Only the text of the page, in the colours of the desktop.</summary>
    [ObservableProperty]
    public partial bool IsReading { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleReadingCommand))]
    public partial bool HasArticle { get; private set; }

    [ObservableProperty]
    public partial bool IsFinding { get; private set; }

    [ObservableProperty]
    public partial string FindText { get; set; } = "";

    [ObservableProperty]
    public partial string FindResult { get; private set; } = "";

    /// <summary>Where the link under the pointer leads.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? Target { get; private set; }

    [ObservableProperty]
    public partial bool IsBookmarked { get; private set; }

    /// <summary>What was found, in the order of the page.</summary>
    public IReadOnlyList<IReadOnlyList<PageMatch>> Matches { get; private set; } = [];

    public uint Paper { get; private set; } = CssColor.White;

    public bool HasPage => Layout is not null && Error is null;

    /// <summary>Nothing was asked for yet: bookmarks and the last pages are shown.</summary>
    public bool IsStart => Layout is null && Error is null;

    public string Title => _page?.Title is { Length: > 0 } title ? title : Address?.Host ?? L.Current.Apps.NewTab;

    public string StatusText => Target ?? (IsLoading ? L.Current.Apps.PageLoading : "");

    public string ReloadIcon => IsLoading ? "Close" : "Restart";

    /// <summary>Whether everything on the way to the server is encrypted.</summary>
    public bool IsSecure => Address is { } address && WebAddress.IsSecure(address);

    public bool IsInsecure => Address is not null && !IsSecure;

    /// <summary>The page that is shown, or that could not be.</summary>
    public Uri? Address => _index >= 0 ? _entries[_index].Address : null;

    public void Dispose()
    {
        _loading?.Cancel();
        ForgetPictures();
    }

    /// <summary>Opens a page.</summary>
    public void Go(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        address = WebSearch.Unwrap(address);

        // A place on the same page needs no server.
        if (_page is not null && Address is { } current && address.Fragment.Length > 1 && WebAddress.WithoutFragment(address) == WebAddress.WithoutFragment(current))
        {
            Push(new Entry(address) { Page = _page });
            GoToFragment();
            return;
        }

        Push(new Entry(address));
        _ = LoadAsync(_entries[_index]);
    }

    /// <summary>The view tells how much room there is.</summary>
    public void SetWidth(double width)
    {
        width = Math.Floor(width);
        if (width > 0 && width != _width)
        {
            _width = width;
            _ = LayAsync();
        }
    }

    /// <summary>The view tells what can be seen, for coming back later.</summary>
    internal void NotePlace(double place) => _place = Math.Max(0, place);

    internal Bitmap? FindPicture(string source) => _pictures.GetValueOrDefault(source);

    internal bool IsCurrentMatch(PageMatch match) => _match < Matches.Count && Matches[_match].Contains(match);

    internal void ShowTarget(int link) => Target = link >= 0 && Resolve(link) is { } address ? Uri.UnescapeDataString(address.AbsoluteUri) : null;

    internal void RefreshBookmark() => IsBookmarked = Address is { } address && owner.IsBookmarked(address);

    /// <param name="link">Its number in the layout.</param>
    /// <param name="isNewTab">Whether this page stays.</param>
    internal void OpenLink(int link, bool isNewTab)
    {
        if (Resolve(link) is not { } address)
        {
            owner.Shell.Notifications.Add(L.Current.Apps.LinkNotSupported);
        }
        else if (isNewTab)
        {
            owner.OpenInNewTab(address);
        }
        else
        {
            Go(address);
        }
    }

    /// <summary>Takes what was typed: an address, or words to search for.</summary>
    [RelayCommand]
    public void Submit()
    {
        string text = AddressText.Trim();
        if (text.Length > 0)
        {
            Go(WebAddress.TryParse(text, out Uri? address) ? address : WebSearch.GetAddress(text));
        }
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    public void GoBack() => Move(-1);

    [RelayCommand(CanExecute = nameof(CanGoForward))]
    public void GoForward() => Move(1);

    /// <summary>Loads the page again, or stops loading it.</summary>
    [RelayCommand(CanExecute = nameof(CanReload))]
    public void Reload()
    {
        if (IsLoading)
        {
            _loading?.Cancel();
            IsLoading = false;
        }
        else if (_index >= 0)
        {
            _entries[_index].Page = null;
            _entries[_index].Place = _place;
            _ = LoadAsync(_entries[_index]);
        }
    }

    [RelayCommand(CanExecute = nameof(HasArticle))]
    public void ToggleReading()
    {
        IsReading = !IsReading;
        _ = LayAsync();
        ScrollRequested?.Invoke(0);
    }

    [RelayCommand]
    public Task ToggleBookmarkAsync() => Address is not { } address || _page is null ? Task.CompletedTask
        : IsBookmarked ? owner.RemoveBookmarkAsync(address)
        : owner.AddBookmarkAsync(Title, address);

    [RelayCommand]
    public void ToggleFinding()
    {
        IsFinding = !IsFinding && HasPage;
        Find();
    }

    [RelayCommand]
    public void FindNext() => ShowMatch(_match + 1);

    [RelayCommand]
    public void FindPrevious() => ShowMatch(_match - 1);

    partial void OnFindTextChanged(string value) => Find();

    private static PixelSize FitInto(PixelSize size, int width) =>
        new(width, Math.Max(1, (int)Math.Round((double)size.Height * width / size.Width)));

    private bool CanGoBack() => _index > 0;

    private bool CanGoForward() => _index < _entries.Count - 1;

    private bool CanReload() => IsLoading || _index >= 0;

    private Uri? Resolve(int link) =>
        _shownPage is { } page && Layout is { } layout && link < layout.Links.Count && WebAddress.TryResolve(page.BaseAddress, layout.Links[link], out Uri? address)
            ? WebSearch.Unwrap(address)
            : null;

    private void Push(Entry entry)
    {
        if (_index >= 0)
        {
            _entries[_index].Place = _place;
        }

        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(entry);
        SetIndex(_entries.Count - 1);
    }

    private void Move(int step)
    {
        if (_index + step < 0 || _index + step >= _entries.Count)
        {
            return;
        }

        _entries[_index].Place = _place;
        SetIndex(_index + step);
        _ = LoadAsync(_entries[_index]);
    }

    private void SetIndex(int index)
    {
        _index = index;
        for (int i = 0; i < _entries.Count; i++)
        {
            // Pages farther away are loaded again, so that they do not fill the memory.
            if (Math.Abs(i - index) > KeptPages)
            {
                _entries[i].Page = null;
            }
        }

        ShowAddress();
    }

    private void ShowAddress()
    {
        AddressText = Address?.AbsoluteUri ?? "";
        OnPropertyChanged(nameof(IsSecure));
        OnPropertyChanged(nameof(IsInsecure));
        OnPropertyChanged(nameof(Title));
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
        ReloadCommand.NotifyCanExecuteChanged();
        RefreshBookmark();
        owner.RefreshTitle();
    }

    private async Task LoadAsync(Entry entry)
    {
        _loading?.Cancel();
        var loading = new CancellationTokenSource();
        CancellationToken token = loading.Token;
        _loading = loading;
        IsLoading = true;
        Error = null;
        Target = null;
        try
        {
            if (entry.Page is null)
            {
                string languages = owner.Languages;
                Uri address = entry.Address;
                (WebPage? page, Uri? file) = await owner.Shell.Context.RunAsync("browser", () => WebPageLoader.Load(address, languages, token));
                if (token.IsCancellationRequested)
                {
                    return;
                }

                if (file is not null)
                {
                    await DownloadAsync(file);
                    return;
                }

                entry.Page = page;
                entry.Address = page!.Address.Fragment.Length == 0 && address.Fragment.Length > 0 ? new Uri(page.Address.AbsoluteUri + address.Fragment) : page.Address;
            }

            await ShowAsync(entry, token);
        }
        catch (OperationCanceledException)
        {
            // Another page was asked for, or none any more.
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or InvalidDataException)
        {
            if (!token.IsCancellationRequested)
            {
                Fail(entry, exception);
            }
        }
        finally
        {
            if (_loading == loading)
            {
                IsLoading = false;
            }
        }
    }

    private void Fail(Entry entry, Exception exception)
    {
        AppTextSet texts = L.Current.Apps;
        string server = entry.Address.Host;
        WebFailure? failure = (exception as WebFailedException)?.Failure;
        SetPage(null);
        Error = failure switch
        {
            WebFailure.NotTrusted => TextSet.Format(texts.PageNotTrusted, server),
            WebFailure.UnknownServer => TextSet.Format(texts.ServerUnknown, server),
            WebFailure.NoConnection => TextSet.Format(texts.ServerSilent, server),
            WebFailure.TimedOut => TextSet.Format(texts.ServerSilent, server),
            WebFailure.Refused when ((WebFailedException)exception).Status == 404 => TextSet.Format(texts.PageMissing, server),
            _ => exception.Message,
        };
        ShowAddress();
        owner.Shell.Context.Host.Log($"browser failed {failure?.ToString() ?? exception.GetType().Name}");
    }

    private void SetPage(WebPage? page)
    {
        _page = page;
        ForgetPictures();
        Matches = [];

        // The old page can be seen until the new one is ready. Without a page the keys would belong to nobody.
        if (page is null)
        {
            Layout = null;
            _shownPage = null;
        }

        IsReading = IsReading && page?.HasArticle == true;
        IsFinding = false;
    }

    private async Task ShowAsync(Entry entry, CancellationToken token)
    {
        WebPage page = entry.Page!;

        // Looking for the text takes a while on a long page.
        bool hasArticle = await owner.Shell.Context.RunAsync("browser", () => page.HasArticle);
        if (token.IsCancellationRequested)
        {
            return;
        }

        SetPage(page);
        HasArticle = hasArticle;
        ShowAddress();
        await LayAsync();
        if (token.IsCancellationRequested)
        {
            return;
        }

        if (entry.Place > 0)
        {
            ScrollRequested?.Invoke(entry.Place);
        }
        else if (entry.Address.Fragment.Length > 1)
        {
            GoToFragment();
        }
        else
        {
            ScrollRequested?.Invoke(0);
        }

        owner.Shell.Context.Host.Log("browser shows a page");
        _ = owner.NoteVisitAsync(Title, entry.Address);
        await LoadPicturesAsync(page, token);
    }

    private void GoToFragment()
    {
        if (Address is { Fragment.Length: > 1 } address)
        {
            string name = Uri.UnescapeDataString(address.Fragment[1..]);
            ScrollRequested?.Invoke(Layout?.FindPlace(name) ?? 0);
        }
    }

    private async Task DownloadAsync(Uri file)
    {
        await owner.Shell.Context.RunAsync("browser", () =>
            owner.Shell.Context.Runtime.Downloads.Add(owner.Shell.Session, file, BrowserViewModel.GetDownloadFolder(owner.Shell)));

        // The address of a file is no page to come back to.
        _entries.RemoveAt(_index);
        SetIndex(_index - 1);
        owner.Shell.ShowApplication(AppCatalog.Find("downloads")!);
    }

    private async Task LoadPicturesAsync(WebPage page, CancellationToken token)
    {
        long pixels = 0;
        int isNew = 0;
        long shown = Environment.TickCount64;
        int most = Math.Max(400, (int)_width);
        foreach (string source in page.Pictures.Take(MaximumPictures))
        {
            (Bitmap Picture, PixelSize Size)? loaded = await owner.Shell.Context.RunAsync("browser", () => LoadPicture(page, source, most, token));
            if (token.IsCancellationRequested || _page != page)
            {
                loaded?.Picture.Dispose();
                return;
            }

            if (loaded is not { } picture)
            {
                continue;
            }

            pixels += (long)picture.Picture.PixelSize.Width * picture.Picture.PixelSize.Height;
            if (pixels > MaximumPixels)
            {
                picture.Picture.Dispose();
                break;
            }

            _pictures[source] = picture.Picture;
            _pictureSizes[source] = (picture.Size.Width, picture.Size.Height);
            isNew++;
            if (isNew >= PicturesAtOnce || Environment.TickCount64 - shown > PictureInterval)
            {
                await LayAsync();
                (isNew, shown) = (0, Environment.TickCount64);
            }
        }

        if (isNew > 0)
        {
            await LayAsync();
        }

        owner.Shell.Context.Host.Log($"browser pictures={_pictures.Count}");
    }

    private static (Bitmap Picture, PixelSize Size)? LoadPicture(WebPage page, string source, int mostWidth, CancellationToken token)
    {
        try
        {
            if (WebPageLoader.LoadPicture(page, source, token) is not { } file || PictureLoader.Decode(file) is not { } picture)
            {
                return null;
            }

            PixelSize size = picture.PixelSize;
            if (size.Width <= mostWidth)
            {
                return (picture, size);
            }

            // Nothing is shown wider than the window, and a smaller picture is drawn faster.
            using (picture)
            {
                return (picture.CreateScaledBitmap(FitInto(size, mostWidth), BitmapInterpolationMode.MediumQuality), size);
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or NotSupportedException or OperationCanceledException)
        {
            // Its words stand in its place.
            return null;
        }
    }

    private void ForgetPictures()
    {
        foreach (Bitmap picture in _pictures.Values)
        {
            picture.Dispose();
        }

        _pictures.Clear();
        _pictureSizes.Clear();
    }

    private async Task LayAsync()
    {
        if (_isLaying)
        {
            _hasToLayAgain = true;
            return;
        }

        _isLaying = true;
        try
        {
            do
            {
                _hasToLayAgain = false;
                if (_page is not { } page || _width <= 0)
                {
                    return;
                }

                double width = _width;
                ReaderColors? reader = IsReading ? GetReaderColors() : null;
                var sizes = new Dictionary<string, (int Width, int Height)>(_pictureSizes);
                PageFonts fonts = PageFonts.Instance;
                (PageLayout layout, uint paper) = await owner.Shell.Context.RunAsync("browser", () =>
                    (page.Lay(fonts, width, source => sizes.TryGetValue(source, out var size) ? size : null, reader), page.Paper));
                if (_page == page)
                {
                    Paper = paper;
                    _shownPage = page;
                    Layout = layout;
                    if (IsFinding)
                    {
                        Matches = layout.Find(FindText);
                    }

                    PageChanged?.Invoke();
                }
            }
            while (_hasToLayAgain);
        }
        catch (InvalidOperationException exception)
        {
            // There is no memory for a process. The page stays as it is.
            owner.Shell.Notifications.Add(exception.Message, isImportant: true);
        }
        finally
        {
            _isLaying = false;
        }
    }

    private ReaderColors GetReaderColors()
    {
        ThemePalette palette = ThemePalette.Get(owner.Shell.Preferences.Theme, owner.Shell.Preferences.Accent);
        return palette.IsDark ? new ReaderColors(0xFF1A1A1E, 0xFFF7FAFC, 0xFFC084FC) : new ReaderColors(0xFFFFFFFF, 0xFF202023, 0xFF0D47A1);
    }

    private void Find()
    {
        Matches = IsFinding && Layout is { } layout ? layout.Find(FindText) : [];
        _match = 0;

        // The first one below what can be seen now.
        for (int i = 0; i < Matches.Count; i++)
        {
            if (Matches[i][0].Fragment.Y >= _place)
            {
                _match = i;
                break;
            }
        }

        ShowMatch(_match);
    }

    private void ShowMatch(int index)
    {
        if (Matches.Count > 0)
        {
            const double Margin = 120;
            _match = (index + Matches.Count) % Matches.Count;
            ScrollRequested?.Invoke(Math.Max(0, Matches[_match][0].Fragment.Y - Margin));
        }

        FindResult = !IsFinding || FindText.Trim().Length == 0 ? ""
            : Matches.Count == 0 ? L.Current.Apps.TextNotFound
            : $"{_match + 1} / {Matches.Count}";
        PageChanged?.Invoke();
    }

    /// <summary>A page that was opened in this tab.</summary>
    private sealed class Entry(Uri address)
    {
        public Uri Address { get; set; } = address;

        public WebPage? Page { get; set; }

        /// <summary>How far it was scrolled.</summary>
        public double Place { get; set; }
    }
}
