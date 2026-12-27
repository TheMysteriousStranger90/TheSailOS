using Avalonia;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Applications.Web.Scripts;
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

    /// <summary>A page may send its reader on, but not round and round.</summary>
    private const int MaximumOwnMoves = 8;
    private const long OwnMovesInterval = 30_000;

    private readonly List<Entry> _entries = [];
    private readonly Dictionary<string, Bitmap> _pictures = [];
    private readonly HashSet<string> _triedPictures = [];
    private readonly Queue<long> _ownMoves = [];

    /// <summary>Replaced and never changed, because scripts lay out the page on their threads.</summary>
    private Dictionary<string, (int Width, int Height)> _pictureSizes = [];
    private long _pixels;
    private bool _isLoadingPictures;
    private bool _wantsPictures;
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

    /// <summary>A field should get the keys, or none. The flag says that something is wrong with what stands in it.</summary>
    public event Action<HtmlNode?, bool>? FieldRequested;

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

    /// <summary>What a page wants to know before it goes on.</summary>
    [ObservableProperty]
    public partial PageQuestionViewModel? Question { get; private set; }

    /// <summary>The page with its forms and scripts, or <see langword="null"/> while there is none.</summary>
    public PageRuntime? Runtime { get; private set; }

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
        Runtime?.Dispose();
        Question?.Refuse();
        ForgetPictures();
        _page = null;
    }

    /// <summary>Opens a page.</summary>
    public void Go(Uri address) => Go(address, null, isInPlace: false);

    /// <param name="address">Its address.</param>
    /// <param name="from">The page that leads there, or <see langword="null"/> if the user has typed the address.</param>
    /// <param name="isInPlace">Whether there is no way back to the page before.</param>
    private void Go(Uri address, Uri? from, bool isInPlace)
    {
        ArgumentNullException.ThrowIfNull(address);
        address = WebSearch.Unwrap(address);

        // A place on the same page needs no server.
        if (_page is not null && Address is { } current && address.Fragment.Length > 1 && WebAddress.WithoutFragment(address) == WebAddress.WithoutFragment(current))
        {
            Push(new Entry(address) { Page = _page }, isInPlace);
            Runtime?.MoveTo(address, null, isMove: false);
            GoToFragment();
            return;
        }

        Push(new Entry(address) { From = from }, isInPlace);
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
    internal void NotePlace(double place, double height)
    {
        _place = Math.Max(0, place);
        Runtime?.SetWindow(new PageWindow(_place, _width, height));
    }

    /// <summary>Whether a page is the one in this tab.</summary>
    internal bool IsShowing(WebPage page) => _page == page;

    /// <summary>A script has changed the page.</summary>
    internal void ShowNewState()
    {
        if (_page is { } page)
        {
            _ = LayAsync();
            _ = LoadPicturesAsync(page, _loading?.Token ?? CancellationToken.None);
        }
    }

    /// <summary>Makes a layout on the thread of a script that measures something.</summary>
    internal PageLayout? LayForScript(WebPage page)
    {
        Dictionary<string, (int Width, int Height)> sizes = _pictureSizes;
        return _width > 0 ? page.Lay(PageFonts.Instance, _width, source => sizes.TryGetValue(source, out var size) ? size : null) : null;
    }

    /// <summary>Asks the reader something for a page, or for the browser itself.</summary>
    internal void Ask(PageQuestion question, Action<string?> answer, string? title = null)
    {
        // Only one at a time: the one before gets no for an answer.
        Question?.Refuse();
        Question = new PageQuestionViewModel(L, title ?? TextSet.Format(L.Current.Apps.PageSays, Address?.Host ?? ""), question, text =>
        {
            Question = null;
            answer(text);
            PageChanged?.Invoke();
        });
    }

    /// <summary>Does what a page wants, after a click or because of a script.</summary>
    internal void Handle(PageRequest request)
    {
        switch (request.Kind)
        {
            case PageRequestKind.Go when request.Address is not { } address:
                owner.Shell.Notifications.Add(L.Current.Apps.LinkNotSupported);
                break;
            case PageRequestKind.Go when request.IsNewTab && request.Body is null:
                owner.OpenInNewTab(WebSearch.Unwrap(request.Address!));
                break;
            case PageRequestKind.Go when MayMove():
                // A page that sends its reader on at once would catch whoever goes back.
                bool isInPlace = request.IsInPlace || Runtime?.HasGesture == false;
                if (request.Body is null)
                {
                    Go(request.Address!, _page?.Address, isInPlace);
                }
                else
                {
                    Push(new Entry(request.Address!) { Body = request.Body, From = _page?.Address }, isInPlace);
                    _ = LoadAsync(_entries[_index]);
                }

                break;
            case PageRequestKind.Reload when MayMove() && _index >= 0:
                _entries[_index].Page = null;
                _ = LoadAsync(_entries[_index]);
                break;
            case PageRequestKind.Move when MayMove():
                Move((int)request.Place);
                break;
            case PageRequestKind.Rename:
                Push(new Entry(request.Address!) { Page = _page, State = request.State, From = _index >= 0 ? _entries[_index].From : null }, request.IsInPlace);
                break;
            case PageRequestKind.Scroll:
                ScrollRequested?.Invoke(request.Place);
                break;
            case PageRequestKind.Focus:
                FieldRequested?.Invoke(request.Node, request.IsWrong);
                break;
        }
    }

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
            Go(address, _page?.Address, isInPlace: false);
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

    /// <summary>Whether a page that moves its reader without a click has not done so too often.</summary>
    private bool MayMove()
    {
        if (Runtime?.HasGesture != false)
        {
            _ownMoves.Clear();
            return true;
        }

        long now = Environment.TickCount64;
        while (_ownMoves.TryPeek(out long first) && now - first > OwnMovesInterval)
        {
            _ownMoves.Dequeue();
        }

        _ownMoves.Enqueue(now);
        return _ownMoves.Count <= MaximumOwnMoves;
    }

    /// <param name="entry">The new page.</param>
    /// <param name="isInPlace">Whether it takes the place of the one before.</param>
    private void Push(Entry entry, bool isInPlace = false)
    {
        if (_index >= 0)
        {
            _entries[_index].Place = _place;
            if (isInPlace)
            {
                _entries[_index] = entry;
                SetIndex(_index);
                return;
            }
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
        Entry entry = _entries[_index];
        if (_page is not null && entry.Page == _page && Error is null)
        {
            // The same page under another address: its script knows what to show.
            Runtime?.MoveTo(entry.Address, entry.State, isMove: true);
            if (entry.Address.Fragment.Length > 1)
            {
                GoToFragment();
            }
            else
            {
                ScrollRequested?.Invoke(entry.Place);
            }

            return;
        }

        _ = LoadAsync(entry);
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

        if (Runtime is { } runtime)
        {
            runtime.HistoryLength = _entries.Count;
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
                if (entry is { Body: not null, WasSent: true } && !await MaySendAgainAsync())
                {
                    // The page that can be seen stays, with its own address.
                    if (!token.IsCancellationRequested && _page is { } shown)
                    {
                        int known = _entries.FindIndex(other => other.Page == shown);
                        entry.Page = known < 0 ? shown : null;
                        SetIndex(known < 0 ? _index : known);
                    }

                    return;
                }

                entry.WasSent = true;
                WebProfile profile = owner.Shell.Web;
                Uri address = entry.Address;
                var query = new WebQuery(address)
                {
                    Languages = owner.Languages,
                    Cookies = profile.Cookies,
                    Site = entry.From,
                    Body = entry.Body is null ? null : System.Text.Encoding.UTF8.GetBytes(entry.Body),
                };
                bool runsScripts = owner.RunsScripts;
                (WebPage? page, Uri? file) = await owner.Shell.Context.RunAsync("browser", () =>
                {
                    profile.Load();
                    return WebPageLoader.Load(query, runsScripts, token);
                });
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

    private Task<bool> MaySendAgainAsync()
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Ask(new PageQuestion(PageQuestionKind.Choice, L.Current.Apps.SendAgain), answer => completion.TrySetResult(answer is not null), Address?.Host);
        return completion.Task;
    }

    private void SetPage(WebPage? page)
    {
        Question?.Refuse();
        Runtime?.Dispose();
        Runtime = null;

        // Scripts have changed the page that is left, and they cannot go on where they were. It is loaded again.
        foreach (Entry entry in _entries.Where(entry => entry.Page is { HasScripts: true } old && old != page))
        {
            entry.Page = null;
        }

        _page = page;
        if (page is not null)
        {
            WebProfile profile = owner.Shell.Web;
            Runtime = new PageRuntime(
                page, new PageHost(this, page, owner.Shell.Context), new PageServices(profile.Cookies, profile.Storage, owner.Languages, owner.Shell.Context.Runtime.Clock.GetLocalNow().Offset), owner.RunsScripts)
            {
                HistoryLength = _entries.Count,
            };
        }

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
        Runtime?.Start();
        _ = owner.NoteVisitAsync(Title, entry.Address);
        await LoadPicturesAsync(page, token);
        await owner.SaveCookiesAsync();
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

    /// <summary>Loads the pictures that are not here yet. Scripts may add some at any time.</summary>
    private async Task LoadPicturesAsync(WebPage page, CancellationToken token)
    {
        if (_isLoadingPictures)
        {
            _wantsPictures = true;
            return;
        }

        _isLoadingPictures = true;
        try
        {
            do
            {
                _wantsPictures = false;
                IReadOnlyList<string> all = await owner.Shell.Context.RunAsync("browser", () => page.Pictures);
                if (token.IsCancellationRequested || _page != page)
                {
                    return;
                }

                string[] wanted = [.. all.Where(source => !_triedPictures.Contains(source)).Take(MaximumPictures - _triedPictures.Count)];
                if (wanted.Length > 0)
                {
                    await LoadPicturesAsync(page, wanted, token);
                }
            }
            while (_wantsPictures && _page == page && !token.IsCancellationRequested);
        }
        catch (InvalidOperationException)
        {
            // There is no memory for a process now. The words of the pictures stand in their places.
        }
        finally
        {
            _isLoadingPictures = false;
        }

        // Another page may have come meanwhile and was told to wait.
        if (_wantsPictures && _page is { } next && next != page)
        {
            _ = LoadPicturesAsync(next, _loading?.Token ?? CancellationToken.None);
        }
    }

    private async Task LoadPicturesAsync(WebPage page, string[] sources, CancellationToken token)
    {
        int isNew = 0;
        long shown = Environment.TickCount64;
        int most = Math.Max(400, (int)_width);
        CookieJar cookies = owner.Shell.Web.Cookies;
        foreach (string source in sources)
        {
            _triedPictures.Add(source);
            (Bitmap Picture, PixelSize Size)? loaded = await owner.Shell.Context.RunAsync("browser", () => LoadPicture(page, source, most, cookies, token));
            if (token.IsCancellationRequested || _page != page)
            {
                loaded?.Picture.Dispose();
                return;
            }

            if (loaded is not { } picture)
            {
                continue;
            }

            _pixels += (long)picture.Picture.PixelSize.Width * picture.Picture.PixelSize.Height;
            if (_pixels > MaximumPixels)
            {
                picture.Picture.Dispose();
                break;
            }

            _pictures[source] = picture.Picture;
            _pictureSizes = new Dictionary<string, (int Width, int Height)>(_pictureSizes) { [source] = (picture.Size.Width, picture.Size.Height) };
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

    private static (Bitmap Picture, PixelSize Size)? LoadPicture(WebPage page, string source, int mostWidth, CookieJar cookies, CancellationToken token)
    {
        try
        {
            if (WebPageLoader.LoadPicture(page, source, token, cookies) is not { } file || PictureLoader.Decode(file) is not { } picture)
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
        _pictureSizes = [];
        _triedPictures.Clear();
        _pixels = 0;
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
                Dictionary<string, (int Width, int Height)> sizes = _pictureSizes;
                string title = Title;
                PageFonts fonts = PageFonts.Instance;
                (PageLayout layout, uint paper) = await owner.Shell.Context.RunAsync("browser", () =>
                    (page.Lay(fonts, width, source => sizes.TryGetValue(source, out var size) ? size : null, reader), page.Paper));
                if (_page == page)
                {
                    Paper = paper;
                    _shownPage = page;
                    Layout = layout;
                    if (Runtime is { } runtime && reader is null)
                    {
                        runtime.Layout = layout;
                    }

                    if (Title != title)
                    {
                        OnPropertyChanged(nameof(Title));
                        owner.RefreshTitle();
                    }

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

        /// <summary>The page that led here, or <see langword="null"/> if the address was typed.</summary>
        public Uri? From { get; init; }

        /// <summary>The form this page was the answer to.</summary>
        public string? Body { get; init; }

        public bool WasSent { get; set; }

        /// <summary>What a script wants to find again here.</summary>
        public string? State { get; init; }

        /// <summary>How far it was scrolled.</summary>
        public double Place { get; set; }
    }
}
