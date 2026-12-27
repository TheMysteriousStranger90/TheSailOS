using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.History;
using TheSailOS.Core.Notifications;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Apps;
using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.Packages;
using TheSailOS.Desktop.Apps.Player;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Panels;
using TheSailOS.Desktop.Settings.Sections;
using TheSailOS.Desktop.Settings;
using TheSailOS.Desktop.Windows;

namespace TheSailOS.Desktop.Shell;

/// <summary>The desktop of one session: windows, dock, menu, panels and notifications.</summary>
public sealed partial class DesktopViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan s_noticeTime = TimeSpan.FromSeconds(1.5);

    private const int MaximumToasts = 3;
    private static readonly TimeSpan s_screenshotDelay = TimeSpan.FromMilliseconds(300);

    private readonly DesktopContext _context;
    private readonly RootViewModel _root;
    private readonly PreferencesFile _preferencesFile;
    private DesktopPreferences? _unsaved;
    private bool _isSaving;
    private string _loggedState = "";
    private int _shownWorkspace;
    private long _noticeStart;
    private ManagedWindow? _noticeWindow;

    /// <summary>What of the time machine the desktop has seen.</summary>
    private IReadOnlyList<VolumeEntry> _volumes;
    private int _historyRevision;
    private int _lastStep;
    private long _nextLookAtHistory;

    private readonly PackageCatalog _packages = new();
    private int _packageRevision = -1;
    private bool _hasPackages;

    public DesktopViewModel(DesktopContext context, ShellSession session, RootViewModel root)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _root = root;
        Session = session;
        _historyRevision = TimeMachine.Revision;
        _lastStep = TimeMachine.GetSteps(session.Identity) is [.., var last] ? last.Id : 0;
        _preferencesFile = new PreferencesFile(context.Runtime.System.Files);
        Preferences = _preferencesFile.Load(session, context.DefaultPreferences);
        context.Apply(Preferences);
        Web = new WebProfile(context.Runtime.Cookies, session, context.Runtime.Clock);

        Notifications = new NotificationCenter(context.Runtime.Clock) { IsQuiet = Preferences.IsQuiet };
        Notifications.Changed += (_, _) => OnPropertyChanged(nameof(UnreadText));
        Notifications.Shown += ShowToast;
        Switcher = new WindowSwitcher(Manager);
        Workspaces = [.. Enumerable.Range(0, WindowManager.WorkspaceCount).Select(number => new WorkspaceViewModel(Manager, number, L))];
        Manager.Changed += OnWindowsChanged;
        Session.ShowsDesktop = true;
        _volumes = context.Runtime.Volumes.Entries;
        L.PropertyChanged += OnLanguageChanged;
        UpdateDock();
        Refresh();
        if (context.SignIn.IsLive)
        {
            Notifications.Add(context.Texts.LiveNotice);
        }

        if (session.HasDefaultPassword)
        {
            Notifications.Add(context.Texts.DefaultPasswordNotice);
        }

        ShowPicture();
        foreach (AppDefinition app in Preferences.StartApps.Select(AppCatalog.Find).OfType<AppDefinition>())
        {
            Open(app);
        }
    }

    /// <summary>Raised when <see cref="Windows"/> agrees with the manager again.</summary>
    public event EventHandler? WindowsChanged;

    /// <summary>Raised when the active window should get the keys again.</summary>
    public event Action? FocusRequested;

    public DesktopContext Context => _context;

    public RootViewModel Root => _root;

    public Localizer L => _context.Localizer;

    private TimeMachine TimeMachine => _context.Runtime.System.TimeMachine;

    public ShellSession Session { get; }

    /// <summary>What web sites remember about the user.</summary>
    internal WebProfile Web { get; }

    public DesktopPreferences Preferences { get; private set; }

    /// <summary>Files that wait to be pasted, in any window.</summary>
    public FileClipboard? CopiedFiles { get; set; }

    /// <summary>The view sets the real size of the desktop.</summary>
    public WindowManager Manager { get; } = new(new WindowBounds(0, 0, 1280, 800));

    public WindowSwitcher Switcher { get; }

    public NotificationCenter Notifications { get; }

    public ObservableCollection<WindowViewModel> Windows { get; } = [];

    public ObservableCollection<DockItemViewModel> Dock { get; } = [];

    public ObservableCollection<ToastViewModel> Toasts { get; } = [];

    public IReadOnlyList<WorkspaceViewModel> Workspaces { get; }

    /// <summary>Shown over everything after a change to another virtual desktop, or <see langword="null"/>.</summary>
    [ObservableProperty]
    public partial WorkspaceNotice? Notice { get; private set; }

    /// <summary>The applications of the system, and those the user has installed.</summary>
    public IReadOnlyList<AppDefinition> Apps => [.. AppCatalog.All, .. _packages.All];

    public IReadOnlyList<string> PinnedApps => Preferences.Dock ?? [.. AppCatalog.All.Where(app => app.IsPinned).Select(app => app.Id)];

    [ObservableProperty]
    public partial string Time { get; private set; } = "";

    [ObservableProperty]
    public partial string Date { get; private set; } = "";

    /// <summary>The keyboard layout, on the button in the corner.</summary>
    [ObservableProperty]
    public partial string KeyboardCode { get; private set; } = "";

    /// <summary>How many are logged in from other machines, as far as the user may know.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRemote))]
    public partial int RemoteCount { get; private set; }

    public bool HasRemote => RemoteCount > 0;

    /// <summary>The number on the bell, or nothing.</summary>
    public string? UnreadText => Notifications.UnreadCount switch
    {
        0 => null,
        > 9 => "9+",
        int count => count.ToString(CultureInfo.InvariantCulture),
    };

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSomethingOpen), nameof(HasBars))]
    public partial MenuViewModel? Menu { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSomethingOpen), nameof(HasBars))]
    public partial PanelViewModel? Panel { get; private set; }

    /// <summary>Whether a click beside the menu or the panel should close it.</summary>
    public bool IsSomethingOpen => Menu is not null || Panel is not null;

    /// <summary>The clock, the buttons and the dock. A window that fills the screen has it for itself.</summary>
    public bool HasBars => !Manager.IsFullScreen || IsSomethingOpen;

    /// <summary>The windows of Alt+Tab, the chosen one marked; empty when it is not used.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSwitching))]
    public partial IReadOnlyList<SwitcherItem> SwitcherItems { get; private set; } = [];

    public bool IsSwitching => SwitcherItems.Count > 0;

    public void Dispose()
    {
        Panel?.OnClosed();
        Session.ShowsDesktop = false;
        L.PropertyChanged -= OnLanguageChanged;
        Manager.Changed -= OnWindowsChanged;
        foreach (WindowViewModel window in Windows)
        {
            (window.Content as IDisposable)?.Dispose();
        }
    }

    /// <summary>Called twice a second.</summary>
    public void Refresh()
    {
        DateTimeOffset now = _context.Runtime.Clock.GetLocalNow();
        Time = now.ToString(
            (Preferences.Uses12Hours, Preferences.ShowsSeconds) switch
            {
                (true, true) => "h:mm:ss tt",
                (true, false) => "h:mm tt",
                (false, true) => "HH:mm:ss",
                _ => "HH:mm",
            },
            CultureInfo.InvariantCulture);
        Date = Preferences.ShowsDate ? _context.Texts.FormatDate(now) : "";
        KeyboardCode = _context.Runtime.Keyboard.Current.Code.ToUpperInvariant();

        RemoteCount = RemoteSection.GetConnections(this).Count;
        if (Notice is not null && _context.Runtime.Clock.GetElapsedTime(_noticeStart) > s_noticeTime)
        {
            Notice = null;
        }

        FollowVolumes();

        while (Session.Messages.TryDequeue(out string? message))
        {
            _context.Host.Log("desktop notification");
            Notifications.Add(message);
        }

        for (int i = Toasts.Count - 1; i >= 0; i--)
        {
            if (Environment.TickCount64 >= Toasts[i].EndsAt)
            {
                Toasts.RemoveAt(i);
            }
        }

        if (_packageRevision != _context.Runtime.Packages.Revision)
        {
            FollowPackages();
        }

        if (_historyRevision != TimeMachine.Revision && Environment.TickCount64 >= _nextLookAtHistory)
        {
            _historyRevision = TimeMachine.Revision;
            FollowHistory();
        }

        Panel?.Refresh();
        foreach (WindowViewModel window in Windows.Where(window => Manager.IsVisible(window.Window)))
        {
            (window.Content as IRefreshable)?.Refresh();
        }
    }

    /// <summary>Says what somebody has plugged in or pulled out.</summary>
    private void FollowVolumes()
    {
        IReadOnlyList<VolumeEntry> before = _volumes;
        IReadOnlyList<VolumeEntry> now = _context.Runtime.Volumes.Entries;
        if (ReferenceEquals(before, now))
        {
            return;
        }

        _volumes = now;
        AppTextSet texts = _context.Texts.Apps;
        foreach (VolumeEntry lost in before.Where(old => old.Mounted is { } volume && Session.Identity.Is(volume.Ownership.Owner) && !Contains(now, old)))
        {
            _context.Host.Log("desktop volume lost");
            Notifications.Add(TextSet.Format(texts.VolumeLost, lost.Name), isImportant: true);
        }

        foreach (VolumeEntry entry in now.Where(entry => !Contains(before, entry)))
        {
            _context.Host.Log("desktop volume arrived");
            Notifications.Add(TextSet.Format(entry.IsReadable ? texts.VolumeHere : texts.VolumeUnknown, entry.Name));
        }

        static bool Contains(IReadOnlyList<VolumeEntry> entries, VolumeEntry wanted) =>
            entries.Any(entry => ReferenceEquals(entry.Media.Handle, wanted.Media.Handle));
    }

    /// <summary>Uses new preferences at once and saves them in the background.</summary>
    public async void Change(DesktopPreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        Use(preferences);

        // Only the last state matters, so changes made during a save are written together after it.
        _unsaved = preferences;
        if (_isSaving)
        {
            return;
        }

        _isSaving = true;
        try
        {
            while (_unsaved is { } next)
            {
                _unsaved = null;
                await _context.RunAsync("preferences", () =>
                {
                    _preferencesFile.Save(Session, next);
                    return true;
                });
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Notifications.Add(TextSet.Format(_context.Texts.PreferencesNotSaved, exception.Message), isImportant: true);
        }
        finally
        {
            _isSaving = false;
        }
    }

    private void Use(DesktopPreferences preferences)
    {
        Preferences = preferences;
        Notifications.IsQuiet = preferences.IsQuiet;
        _context.Apply(preferences);
        ShowPicture();
        UpdateDock();
        Refresh();
        _context.Host.Log(
            $"desktop language={preferences.Language} theme={preferences.Theme} accent={preferences.Accent} scale={preferences.Scale} wallpaper={preferences.Wallpaper}");
    }

    /// <summary>Somebody went back in time, here or in a terminal: the preferences and the lists of files may be others now.</summary>
    private async void FollowHistory()
    {
        DesktopPreferences before = Preferences;
        bool hasTravelled;
        DesktopPreferences? loaded;
        try
        {
            (hasTravelled, loaded) = await _context.RunAsync("history", () =>
            {
                int last = _lastStep;
                HistoryStep[] steps = [.. TimeMachine.GetSteps(Session.Identity).Where(step => step.Id > last)];
                HistoryChange[] changes = [.. steps.Where(step => step.Kind != StepKind.Normal).SelectMany(step => step.Changes)];
                string file = Session.Resolve(PreferencesFile.Path).Value;
                DesktopPreferences? found = changes.Any(change => change.Subject == file) ? _preferencesFile.Load(Session, _context.DefaultPreferences) : null;
                _lastStep = steps is [.., var newest] ? newest.Id : last;
                return (changes.Length > 0, found);
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // No memory for a process, for example. Nobody asked for this, so it is tried again a little later without a word.
            _context.Host.Log($"desktop history postponed {exception.GetType().Name}");
            _historyRevision = -1;
            _nextLookAtHistory = Environment.TickCount64 + 5000;
            return;
        }

        // What the user has chosen meanwhile is newer.
        if (loaded is not null && Preferences == before && _unsaved is null && !_isSaving)
        {
            Use(loaded);
        }

        if (hasTravelled)
        {
            _packageRevision = -1;
            foreach (FilesViewModel files in Windows.Select(window => window.Content).OfType<FilesViewModel>())
            {
                files.Folder?.ReloadCommand.Execute(null);
            }
        }
    }

    /// <summary>Reads the packages again: the shell, another window or the time machine may have changed them.</summary>
    private async void FollowPackages()
    {
        _packageRevision = _context.Runtime.Packages.Revision;
        IReadOnlyList<InstalledPackage> all;
        try
        {
            all = await _context.RunAsync("packages", () => _context.Runtime.Packages.List(Session));
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            // Tried again with the next change.
            _context.Host.Log($"desktop packages postponed {exception.GetType().Name}");
            return;
        }

        bool isFirst = !_hasPackages;
        _hasPackages = true;
        if (_packages.Update(all))
        {
            UpdateDock();
        }

        if (isFirst)
        {
            foreach (AppDefinition app in Preferences.StartApps.Select(_packages.Find).OfType<AppDefinition>())
            {
                Open(app);
            }
        }
    }

    /// <summary>The dock: opens the application, or shows and hides its windows.</summary>
    public void ShowApplication(AppDefinition app)
    {
        ArgumentNullException.ThrowIfNull(app);
        CloseAll();
        if (!Manager.ShowApplication(app.Id))
        {
            Open(app);
        }
    }

    internal AppDefinition? FindApp(string id) => AppCatalog.Find(id) ?? _packages.Find(id);

    /// <summary>Opens the settings at one of their sections.</summary>
    public void ShowSettings(string section)
    {
        CloseAll();
        ManagedWindow? window = Manager.Windows.FirstOrDefault(window => window.AppId == AppCatalog.SettingsId);
        if (window is null)
        {
            Open(AppCatalog.Find(AppCatalog.SettingsId)!);
        }
        else
        {
            Manager.Activate(window);
        }

        Windows.Select(shown => shown.Content).OfType<SettingsViewModel>().FirstOrDefault()?.Show(section);
    }

    public void CloseWindows(AppDefinition app)
    {
        ArgumentNullException.ThrowIfNull(app);
        foreach (WindowViewModel window in Windows.Where(window => window.App == app).ToArray())
        {
            _ = CloseAsync(window);
        }
    }

    /// <summary>Closes a window unless its user wants to keep what is in it.</summary>
    /// <returns>Whether it is closed.</returns>
    public async Task<bool> CloseAsync(WindowViewModel window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Content is ICloseGuard guard && !await guard.CanCloseAsync())
        {
            return false;
        }

        Manager.Close(window.Window);
        return true;
    }

    /// <summary>Alt+Q.</summary>
    public void CloseActive()
    {
        if (Windows.FirstOrDefault(window => window.Window == Manager.Active) is { } active)
        {
            _ = CloseAsync(active);
        }
    }

    /// <summary>For an application that is done.</summary>
    internal void CloseWindowOf(object content)
    {
        if (Windows.FirstOrDefault(window => window.Content == content) is { } window)
        {
            Manager.Close(window.Window);
        }
    }

    /// <summary>Lets a window fill the whole screen and says how one gets out of it, or puts it back.</summary>
    public void ToggleFullScreen(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        CloseAll();
        Manager.ToggleFullScreen(window);
        if (window.Placement == WindowPlacement.FullScreen)
        {
            _noticeWindow = window;
            Notice = new WorkspaceNotice(L.Current.FullScreen, L.Current.FullScreenHint);
            _noticeStart = _context.Runtime.Clock.GetTimestamp();
        }
    }

    /// <summary>Opens a page in the browser.</summary>
    public void OpenAddress(Uri address)
    {
        CloseAll();
        if (FindApp("browser") is { } app && Open(app) is BrowserViewModel { Current: BrowserTabViewModel tab })
        {
            tab.Go(address);
        }
    }

    /// <summary>Opens a new window of an application with a file.</summary>
    public void OpenWith(string appId, SailPath path)
    {
        CloseAll();
        if (FindApp(appId) is { } app && Open(app) is IFileApp opened)
        {
            opened.Open(path);
        }
    }

    /// <summary>Opens a file with the application that fits.</summary>
    public void OpenFile(FileEntry entry)
    {
        switch (FileKinds.Get(entry))
        {
            case FileKind.Folder:
                OpenWith("files", entry.Path);
                break;
            case FileKind.Picture:
                OpenWith("images", entry.Path);
                break;
            case FileKind.Sound:
                Play(entry.Path);
                break;
            case FileKind.Package:
                OpenWith("packages", entry.Path);
                break;
            case FileKind.Archive:
                _ = UnpackAsync(entry.Path);
                break;
            default:
                OpenWith("editor", entry.Path);
                break;
        }
    }

    /// <summary>Shows what is in an archive and unpacks it beside it, or into the home directory if that is not allowed.</summary>
    public async Task UnpackAsync(SailPath archive)
    {
        const int ShownNames = 8;

        ArgumentNullException.ThrowIfNull(archive);
        AppTextSet texts = _context.Texts.Apps;
        Core.SailSystem system = _context.Runtime.System;
        try
        {
            (int count, string names) = await _context.RunAsync("archive", () =>
            {
                var shown = new List<string>();
                int files = 0;
                ArchiveReader.Read(system.Files.OpenReader(Session.Identity, archive), (entry, _) =>
                {
                    files += entry.IsDirectory ? 0 : 1;
                    if (!entry.IsDirectory && shown.Count < ShownNames)
                    {
                        shown.Add(entry.Names[^1]);
                    }
                }, RequireSession);
                return (files, string.Join(", ", shown) + (files > shown.Count ? "…" : ""));
            });
            if (!await _root.AskAsync(TextSet.Format(texts.UnpackQuestion, archive.Name), TextSet.Format(texts.ArchiveContents, count, names), texts.Unpack))
            {
                return;
            }

            (SailPath target, int skipped) = await _context.RunAsync("archive", () =>
                system.Transfers.Unpack(Session.Identity, archive, FindPlace(archive.Parent), _ => RequireSession()));
            _context.Host.Log("desktop unpacked an archive");
            if (skipped > 0)
            {
                Notifications.Add(TextSet.Format(texts.LinksLeftOut, skipped, archive.Name));
            }

            OpenWith("files", system.Files.GetEntry(Session.Identity, target).IsDirectory ? target : target.Parent);
        }
        catch (OperationCanceledException)
        {
            // The user has cancelled it, and nothing of it is left.
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            Notifications.Add(exception.Message, isImportant: true);
        }

        SailPath FindPlace(SailPath beside)
        {
            try
            {
                system.Files.RequireWritable(Session.Identity, beside.Combine(ArchiveReader.GetTitle(archive.Name)));
                return beside;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
            {
                return Session.Account.HomeDirectory;
            }
        }

        void RequireSession()
        {
            if (!Session.IsActive)
            {
                throw new OperationCanceledException();
            }
        }
    }

    public void TogglePinned(AppDefinition app)
    {
        ArgumentNullException.ThrowIfNull(app);
        Change(Preferences with
        {
            Dock = PinnedApps.Contains(app.Id) ? [.. PinnedApps.Where(id => id != app.Id)] : [.. PinnedApps, app.Id],
        });
    }

    [RelayCommand]
    public void ToggleMenu()
    {
        bool isOpen = Menu is not null;
        CloseAll();
        if (!isOpen)
        {
            Menu = CreateMenu();
            _context.Host.Log("desktop menu");
        }
    }

    /// <summary>Opens the panel of a button in the corner, or closes it if it is open.</summary>
    [RelayCommand]
    public void TogglePanel(string id)
    {
        bool isOpen = Panel?.Id == id;
        CloseAll();
        if (!isOpen)
        {
            Panel = id switch
            {
                "network" => new NetworkPanelViewModel(_context, _root),
                "remote" => new RemotePanelViewModel(_context, this),
                "sound" => new SoundPanelViewModel(_context),
                "language" => new LanguagePanelViewModel(_context, this),
                "appearance" => new AppearancePanelViewModel(_context, this),
                "notifications" => new NotificationsPanelViewModel(_context, this),
                _ => new SessionPanelViewModel(_context, this),
            };
            Panel.Refresh();
            if (id == "notifications")
            {
                Toasts.Clear();
            }

            _context.Host.Log($"desktop panel={Panel.Id}");
        }
    }

    /// <summary>Closes the menu and the panel.</summary>
    [RelayCommand]
    public void CloseAll()
    {
        Menu = null;
        PanelViewModel? panel = Panel;
        Panel = null;
        panel?.OnClosed();
        RequestFocus();
    }

    /// <summary>Something that had the keys is gone: the menu, a question, the lock.</summary>
    internal void RequestFocus() => FocusRequested?.Invoke();

    /// <summary>Alt+Tab, and the key above Tab for the other direction.</summary>
    public void SwitchWindow(int step)
    {
        CloseAll();
        Switcher.Move(step);
        UpdateSwitcher();
    }

    /// <summary>Alt was let go.</summary>
    public void AcceptSwitch()
    {
        if (Switcher.IsOpen)
        {
            Switcher.Accept();
            UpdateSwitcher();
        }
    }

    public void CancelSwitch()
    {
        Switcher.Cancel();
        UpdateSwitcher();
    }

    public void Lock()
    {
        CloseAll();
        CancelSwitch();
        _root.LockNow();
    }

    public void ShowTextConsole()
    {
        CloseAll();
        _context.Host.ShowTextConsole();
    }

    /// <summary>Alt+P: puts a picture of the screen into the documents.</summary>
    public async Task TakeScreenshotAsync()
    {
        using var picture = new MemoryStream();
        try
        {
            _context.Host.SaveScreen(picture);
            string name = _context.Runtime.Clock.GetLocalNow().ToString("'screen 'yyyy-MM-dd HH-mm-ss'.png'", CultureInfo.InvariantCulture);
            SailPath path = Session.Account.HomeDirectory.Combine("Documents").Combine(name);
            await _context.RunAsync("screenshot", () =>
            {
                _context.Runtime.System.Files.WriteAllBytes(Session.Identity, path, picture.GetBuffer().AsSpan(0, (int)picture.Length));
                return true;
            });
            _context.Host.Log("desktop screenshot");
            Notifications.Add(TextSet.Format(_context.Texts.Apps.ScreenshotSaved, path.Value));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Notifications.Add(exception.Message, isImportant: true);
        }
    }

    public async Task LogOutAsync()
    {
        CloseAll();
        if (await MayLeaveAsync() && await _root.AskAsync(_context.Texts.LogOutQuestion, Windows.Count > 0 ? _context.Texts.WindowsWillClose : "", _context.Texts.LogOut))
        {
            _root.SignOut();
        }
    }

    public async Task TurnOffAsync(bool isRestart)
    {
        CloseAll();
        TextSet texts = _context.Texts;
        if (await MayLeaveAsync() && await _root.AskAsync(
            isRestart ? texts.RestartQuestion : texts.ShutDownQuestion,
            Windows.Count > 0 ? texts.WindowsWillClose : "",
            isRestart ? texts.Restart : texts.ShutDown))
        {
            await _root.TurnOffAsync(isRestart);
        }
    }

    /// <summary>Asks about each window with something to lose.</summary>
    private async Task<bool> MayLeaveAsync()
    {
        foreach (ICloseGuard guard in Windows.Select(window => window.Content).OfType<ICloseGuard>().ToArray())
        {
            if (!await guard.CanCloseAsync())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>One player is enough: the sound card plays only one sound at a time.</summary>
    private void Play(SailPath path)
    {
        if (Windows.FirstOrDefault(window => window.Content is PlayerViewModel) is { } open)
        {
            Manager.Activate(open.Window);
            ((PlayerViewModel)open.Content).Open(path);
        }
        else
        {
            OpenWith("player", path);
        }
    }

    private object? Open(AppDefinition app)
    {
        object content;
        try
        {
            RequireMemory();
            content = app.Create(this);
        }
#pragma warning disable CA1031 // An application that does not start must not take the desktop with it.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            _context.Host.Log($"desktop {app.Id} failed: {exception.GetType().Name}");
            Notifications.Add(TextSet.Format(_context.Texts.AppFailed, app.Title(_context.Texts), exception.Message), isImportant: true);
            return null;
        }

        // The view model has to exist before the manager reports the window.
        Manager.Changed -= OnWindowsChanged;
        ManagedWindow window = Manager.Open(app.Id, app.Width, app.Height);
        Manager.Changed += OnWindowsChanged;
        Windows.Add(new WindowViewModel(this, window, app, content));
        OnWindowsChanged(this, EventArgs.Empty);
        return content;
    }

    /// <summary>
    /// Without memory not even a key can be read any more, and the kernel stops. So a window does not open while there is
    /// too little left for the system itself.
    /// </summary>
    private void RequireMemory()
    {
        const long LeastMemory = 8 * 1024 * 1024;

        if (_context.Runtime.Probe.FreeMemory < LeastMemory)
        {
            GC.Collect();
            if (_context.Runtime.Probe.FreeMemory < LeastMemory)
            {
                throw new InvalidOperationException(_context.Texts.Apps.NotEnoughMemory);
            }
        }
    }

    private MenuViewModel CreateMenu()
    {
        TextSet texts = _context.Texts;
        TextSet[] all = [.. Enum.GetValues<InterfaceLanguage>().Select(TextSet.For)];
        var actions = new List<MenuEntry>
        {
            Create("lock", "Lock", static set => set.Lock, Lock),
            Create("logout", "Leave", static set => set.LogOut, () => _ = LogOutAsync()),
            Create("restart", "Restart", static set => set.Restart, () => _ = TurnOffAsync(isRestart: true)),
            Create("shutdown", "Power", static set => set.ShutDown, () => _ = TurnOffAsync(isRestart: false)),
            Create("screenshot", "Picture", static set => set.Apps.Screenshot, () =>
            {
                CloseAll();

                // The menu has to be gone from the screen first.
                DispatcherTimer.RunOnce(() => _ = TakeScreenshotAsync(), s_screenshotDelay);
            }),
            CreatePanel("network", "Network", static set => set.Network),
            CreatePanel("sound", "Sound", static set => set.Sound),
            CreatePanel("language", "Keyboard", static set => set.Language),
            CreatePanel("appearance", "Moon", static set => set.Appearance),
            CreatePanel("notifications", "Bell", static set => set.Notifications),
        };
        if (_context.Host.HasTextConsole)
        {
            actions.Add(Create("console", "Console", static set => set.TextConsole, ShowTextConsole));
        }

        actions.AddRange(SettingsCatalog.All.Select(section => new MenuEntry(
            "settings-" + section.Id, section.Icon, section.Title(texts.Settings), texts.Settings.Title,
            [.. all.Select(set => section.Title(set.Settings))], () => ShowSettings(section.Id))));

        return new MenuViewModel(
            [
                .. Apps.Select(app => new MenuEntry(
                    app.Id, app.Icon, app.Title(texts), app.Description(texts), [.. all.Select(app.Title), app.Id], () => ShowApplication(app))),
            ],
            actions,
            L);

        MenuEntry Create(string id, string icon, Func<TextSet, string> title, Action run) =>
            new(id, icon, title(texts), texts.Action, [.. all.Select(title), id], run);

        MenuEntry CreatePanel(string id, string icon, Func<TextSet, string> title) => Create(id, icon, title, () => TogglePanel(id));
    }

    /// <summary>Reads the own picture for the wallpaper, with the rights of the user.</summary>
    private async void ShowPicture()
    {
        if (!_context.IsPictureMissing)
        {
            return;
        }

        string file = Preferences.WallpaperFile;
        try
        {
            Bitmap picture = await _context.RunAsync("wallpaper", () => PictureLoader.Load(this, Session.Resolve(file)));

            // The user may have chosen something else meanwhile, or logged out.
            if (Preferences.WallpaperFile == file && _root.Desktop is { } desktop && desktop == this)
            {
                _context.ShowPicture(file, picture);
                _context.Host.Log("desktop shows the own wallpaper");
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            Notifications.Add(TextSet.Format(_context.Texts.Settings.PictureFailed, exception.Message), isImportant: true);
        }
    }

    /// <summary>The card may need a moment to finish the sound before.</summary>
    private async Task BeepAsync()
    {
        try
        {
            await _context.RunAsync("sound", () => _context.Runtime.Sound.Beep(740, 120));
        }
        catch (InvalidOperationException)
        {
            // There is no memory for it now. The notification can be seen.
        }
    }

    private void ShowToast(Notification notification)
    {
        if (Preferences.HasNotificationSound)
        {
            _ = BeepAsync();
        }

        // The list of notifications shows it already.
        if (Panel is NotificationsPanelViewModel)
        {
            return;
        }

        if (Toasts.Count == MaximumToasts)
        {
            Toasts.RemoveAt(0);
        }

        Toasts.Add(new ToastViewModel(
            notification, Environment.TickCount64 + (1000 * Preferences.NotificationSeconds), toast => Toasts.Remove(toast), () => TogglePanel("notifications")));
    }

    private void ShowWorkspaceNotice()
    {
        if (Manager.CurrentWorkspace == _shownWorkspace)
        {
            // Somebody goes on working. Other changes may still belong to the click that has brought it.
            Notice = Manager.Active == _noticeWindow ? Notice : null;
            return;
        }

        _shownWorkspace = Manager.CurrentWorkspace;
        _noticeWindow = Manager.Active;
        string[] titles = [.. Windows.Where(window => window.Window.Workspace == _shownWorkspace).Select(static window => window.Title)];
        Notice = new WorkspaceNotice(
            TextSet.Format(L.Current.Desktop, _shownWorkspace + 1),
            titles.Length > 0 ? string.Join('\n', titles) : L.Current.DesktopEmpty);
        _noticeStart = _context.Runtime.Clock.GetTimestamp();
    }

    private void OnWindowsChanged(object? sender, EventArgs args)
    {
        for (int i = Windows.Count - 1; i >= 0; i--)
        {
            WindowViewModel window = Windows[i];
            if (Manager.Windows.Contains(window.Window))
            {
                window.Refresh();
            }
            else
            {
                Windows.RemoveAt(i);
                (window.Content as IDisposable)?.Dispose();
            }
        }

        foreach (WorkspaceViewModel workspace in Workspaces)
        {
            workspace.Refresh();
        }

        ShowWorkspaceNotice();
        UpdateDock();
        OnPropertyChanged(nameof(HasBars));
        LogWindows();
        WindowsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs change)
    {
        Refresh();
        OnWindowsChanged(sender, EventArgs.Empty);
    }

    /// <summary>The kept applications first, then the others that are open.</summary>
    private void UpdateDock()
    {
        AppDefinition[] apps =
        [
            .. PinnedApps.Select(FindApp).OfType<AppDefinition>(),
            .. Windows.Select(window => window.App).Where(app => !PinnedApps.Contains(app.Id)).Distinct(),
        ];
        if (!Dock.Select(item => item.App).SequenceEqual(apps))
        {
            Dock.Clear();
            foreach (AppDefinition app in apps)
            {
                Dock.Add(new DockItemViewModel(this, app, L));
            }
        }

        foreach (DockItemViewModel item in Dock)
        {
            item.Refresh();
        }
    }

    private void UpdateSwitcher() => SwitcherItems =
    [
        .. Switcher.Choices.Select(choice => Windows.First(window => window.Window == choice))
            .Select(window => new SwitcherItem(window.Icon, window.Title, window.Window == Switcher.Selected)),
    ];

    /// <summary>One line for each new state, not for each step of a movement. tools/Test-Kernel.ps1 waits for them.</summary>
    private void LogWindows()
    {
        ManagedWindow? active = Manager.Active;
        string state = $"desktop windows={Windows.Count} active={active?.AppId ?? "none"} placement={active?.Placement} workspace={Manager.CurrentWorkspace + 1}";
        if (state != _loggedState)
        {
            _loggedState = state;
            _context.Host.Log(state);
        }
    }
}
