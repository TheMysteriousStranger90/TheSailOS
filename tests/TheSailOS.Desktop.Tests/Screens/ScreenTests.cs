using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using TheSailOS.AvaloniaBackend;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Imaging;
using TheSailOS.AvaloniaBackend.Platform;
using TheSailOS.Core;
using TheSailOS.Core.Applications.Drawing;
using TheSailOS.Core.Applications.Sheets;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Input;
using TheSailOS.Core.Network.Remote;
using WebServer = TheSailOS.Core.Tests.Fakes.WebServer;
using TheSailOS.Core.Packages;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Windowing;
using TheSailOS.Core.Tests.Network.Remote.Screen;
using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Apps.Calculator;
using TheSailOS.Desktop.Apps.Clock;
using TheSailOS.Desktop.Apps.Disks;
using TheSailOS.Desktop.Apps.Downloads;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Events;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.Games;
using TheSailOS.Desktop.Apps.Images;
using TheSailOS.Desktop.Apps.Monitor;
using TheSailOS.Desktop.Apps.Notes;
using TheSailOS.Desktop.Apps.Packages;
using TheSailOS.Desktop.Apps.Paint;
using TheSailOS.Desktop.Apps.Planner;
using TheSailOS.Desktop.Apps.Player;
using TheSailOS.Desktop.Apps.Sheets;
using TheSailOS.Desktop.Apps.Terminal;
using TheSailOS.Desktop.Apps.TimeTravel;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Remote;
using TheSailOS.Desktop.Settings;
using TheSailOS.Desktop.Settings.Rows;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Tests.Screens;

/// <summary>
/// Uses the whole desktop with mouse and keyboard on the real backend, exactly as the kernel does. Avalonia can be
/// started once per process and only on one thread, so this is one test that walks through the screens.
/// </summary>
public sealed class ScreenTests : IDisposable
{
    private readonly MemorySink _sink = new(1280, 800);
    private readonly TestDesktop _test = new();
    private readonly List<Task> _pictures = [];
    private SailAvaloniaHost? _host;
    private RootViewModel? _root;

    private SailAvaloniaHost Host => _host ?? throw new InvalidOperationException("The host was not started.");

    private RootViewModel Root => _root ?? throw new InvalidOperationException("The host was not started.");

    private DesktopViewModel Desktop => Root.Desktop ?? throw new InvalidOperationException("Nobody is logged in.");

    [Fact]
    public void Desktop_UsedWithMouseAndKeyboard_DoesWhatItShows()
    {
        _host = SailAvaloniaHost.Start<App>(
            _sink,
            () => new RootView { DataContext = _root = new RootViewModel(_test.Context) },
            new EmbeddedFont(DesktopFont.Folder, DesktopFont.Family));
        _test.Screen = _host;
        Run();

        // The first part of the walk works with these three.
        _test.Volume.WriteFile("/Home/anna/.desktop", "dock=about shortcuts settings\n");
        LogIn();
        UseMenuAndWindows();
        UseKeyboard();
        UsePanels();
        UseSettings();
        UseFilesAndEditor();
        UseTerminal();
        UseSmallApplications();
        UseTimeMachine();
        UseSheets();
        UsePaint();
        UsePlanners();
        UsePlayer();
        UseBrowser();
        UseForms();
        UsePackages();
        PlugInSticks();
        LetOthersIn();
        PlayGames();
        UseGallery();
        AskAnAdministrator();
        FillTheScreen();
        LockAndLeave();
        SetUpADisk();
    }

    public void Dispose()
    {
        Task.WaitAll([.. _pictures]);
        _test.Dispose();
    }

    private void LogIn()
    {
        Assert.Equal(["desktop login"], _test.Log);
        Save("login");
        Click("RussianButton");
        Save("login-russian");
        Assert.Equal("Добро пожаловать на борт", Root.SignIn!.Title);
        Click("EnglishButton");

        Click("NameBox");
        Type("anna");
        Press(Key.Tab);
        Type("wrong");
        Press(Key.Enter);
        WaitUntil(() => Root.SignIn?.Message is not null);
        Save("login-wrong");
        Assert.Equal("Wrong name or password.", Root.SignIn!.Message);
        Assert.Equal("", Root.SignIn.Password);

        Click("PasswordBox");
        Type(TemporarySystem.AnnaPassword);
        Press(Key.Enter);
        WaitUntil(() => Root.Desktop is not null);
        Save("desktop");
        Assert.Equal("anna", Desktop.Session.UserName);
        Assert.Contains(_test.Context.Runtime.Sessions.Entries, entry => entry.Session == Desktop.Session);
        AssertScreenIsUpToDate();
    }

    private void UseMenuAndWindows()
    {
        Click("MenuButton");
        Save("menu");
        Type("shor");
        Save("menu-search");
        Press(Key.Enter);
        Assert.Equal("shortcuts", Desktop.Manager.Active?.AppId);
        Assert.Null(Desktop.Menu);

        Click("about");
        Assert.Equal("about", Desktop.Manager.Active?.AppId);
        Save("windows");
        AssertScreenIsUpToDate();

        // Drag the window by its title, then to the left edge.
        ManagedWindow about = Desktop.Manager.Active!;
        WindowBounds before = Desktop.Manager.GetBounds(about);
        Drag(before.X + 100, before.Y + 20, before.X + 160, before.Y + 60, release: true);
        Assert.Equal(before with { X = before.X + 60, Y = before.Y + 40 }, Desktop.Manager.GetBounds(about));
        Assert.All(_sink.LastChange, rect => Assert.True(rect.Width < 1000, $"Moving a window redrew {rect}."));

        WindowBounds moved = Desktop.Manager.GetBounds(about);
        Drag(moved.X + 100, moved.Y + 20, 2, 400, release: false);
        Save("snap-preview");
        Host.Input.SetLeftButton(false);
        Run();
        Assert.Equal(WindowPlacement.Left, about.Placement);
        Save("snap");
        AssertScreenIsUpToDate();

        // A corner of the other window.
        ManagedWindow shortcuts = Desktop.Manager.Windows.Single(window => window.AppId == "shortcuts");
        Click("shortcuts");
        Assert.Same(shortcuts, Desktop.Manager.Active);
        WindowBounds size = Desktop.Manager.GetBounds(shortcuts);
        Drag(size.Right - 3, size.Bottom - 3, size.Right + 37, size.Bottom - 53, release: true);
        Assert.Equal(size with { Width = size.Width + 40, Height = size.Height - 50 }, Desktop.Manager.GetBounds(shortcuts));

        // Buttons and a double click on the title.
        ClickIn(shortcuts, "MaximizeButton");
        Assert.Equal(WindowPlacement.Maximized, shortcuts.Placement);
        Save("maximized");
        ClickAt(600, 90);
        ClickAt(600, 90);
        Assert.Equal(WindowPlacement.Normal, shortcuts.Placement);
        ClickIn(shortcuts, "MinimizeButton");
        Assert.True(shortcuts.IsMinimized);
        Assert.Same(about, Desktop.Manager.Active);
        ClickIn(about, "CloseButton");
        Assert.Single(Desktop.Windows);
    }

    private void UseKeyboard()
    {
        Click("about");
        ManagedWindow about = Desktop.Manager.Active!;
        Click("shortcuts");
        ManagedWindow shortcuts = Desktop.Manager.Active!;

        // Clicks that are faster than the windows they show.
        int shown = _test.Log.Count(line => line.Contains("windows=2", StringComparison.Ordinal));
        MoveTo("shortcuts");
        for (int i = 0; i < 10; i++)
        {
            Host.Input.SetLeftButton(true);

            // The window of the last click appears while the button is down again.
            Host.RunUntilIdle(5);
            Host.Input.SetLeftButton(false);
        }

        Run();
        Assert.Equal(shown + 10, _test.Log.Count(line => line.Contains("windows=2", StringComparison.Ordinal)));

        // Alt stays down while Tab chooses.
        Host.Input.SetModifiers(KeyModifiers.Alt);
        Press(Key.Tab, KeyModifiers.Alt);
        Save("switcher");
        Assert.True(Desktop.IsSwitching);
        Assert.Same(shortcuts, Desktop.Manager.Active);
        Host.Input.SetModifiers(KeyModifiers.None);
        Run();
        Assert.False(Desktop.IsSwitching);
        Assert.Same(about, Desktop.Manager.Active);

        Press(Key.D, KeyModifiers.Alt);
        Assert.Equal(WindowPlacement.Right, about.Placement);
        Press(Key.S, KeyModifiers.Alt);
        Assert.Equal(WindowPlacement.Normal, about.Placement);

        Press(Key.D3, KeyModifiers.Alt);
        Assert.Equal(2, Desktop.Manager.CurrentWorkspace);
        Assert.Null(Desktop.Manager.Active);
        Assert.Equal("Desktop 3", Desktop.Notice?.Title);
        Save("workspace-empty");
        AssertScreenIsUpToDate();
        _test.Volume.Clock.Advance(TimeSpan.FromSeconds(2));
        WaitUntil(() => Desktop.Notice is null);

        // The same with the mouse, which reports more than one change.
        Host.Input.MovePointer(83, 744);
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);
        Run();
        Assert.Equal(1, Desktop.Manager.CurrentWorkspace);
        Assert.Equal("Desktop 2", Desktop.Notice?.Title);
        Press(Key.D1, KeyModifiers.Alt);
        Assert.Same(about, Desktop.Manager.Active);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.DoesNotContain(about, Desktop.Manager.Windows);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);

        // The search understands the wrong keyboard layout.
        Press(Key.LWin);
        Type("фищге");
        Assert.Equal("about", Desktop.Menu?.Selected?.Id);
        Press(Key.Escape);
        Assert.Null(Desktop.Menu);
    }

    private void UsePanels()
    {
        Click("LanguageButton");
        Click("language-IT");
        Save("panel-language");
        Assert.Equal("venerdì 25 dicembre", Desktop.Date);
        Click("layout-ru");
        Assert.Same(KeyboardLayouts.Russian, _test.Keyboard.Layout);
        Click("layout-en");
        Click("language-EN");

        Click("AppearanceButton");
        Click("DayButton");
        Save("day");
        Assert.Equal(DesktopTheme.Day, Desktop.Preferences.Theme);
        Click("LargerButton");
        Click("LargerButton");
        Assert.Equal(1.5, Host.Scaling);
        Assert.Equal(new WindowBounds(0, 72, 853, 357), Desktop.Manager.WorkArea);
        Click("shortcuts");
        Save("scale-150");
        WindowBounds bounds = Desktop.Manager.GetBounds(Desktop.Manager.Active!);
        Assert.True(bounds.Bottom <= Desktop.Manager.WorkArea.Bottom, $"{bounds}");
        Click("AppearanceButton");
        Click("NightButton");
        Click("SmallerButton");
        Click("SmallerButton");

        Press(Key.Q, KeyModifiers.Alt);

        // Everything is kept for the next session.
        WaitUntil(() => _test.Volume.ReadFile("/Home/anna/.desktop").Contains("scale=100", StringComparison.Ordinal));
        Assert.Contains("theme=night", _test.Volume.ReadFile("/Home/anna/.desktop"), StringComparison.Ordinal);

        _test.Context.Runtime.Sessions.Notify("anna", "Timer 1: the tea is ready");
        WaitUntil(() => Desktop.Toasts.Count == 1);
        Save("toast");
        Assert.Equal("1", Desktop.UnreadText);
        Press(Key.N, KeyModifiers.Alt);
        Save("panel-notifications");
        Assert.Null(Desktop.UnreadText);
        Assert.Empty(Desktop.Toasts);
        Click("ClearButton");
        Assert.Empty(Desktop.Notifications.Items);

        Click("SoundButton");
        Save("panel-sound");
        Click("SessionButton");
        Save("panel-session");
        Click("ConsoleButton");
        Assert.Equal(1, _test.ConsoleSwitches);
        Assert.False(Desktop.IsSomethingOpen);

        Click("NetworkButton");
        ClickAt(300, 300);
        Assert.False(Desktop.IsSomethingOpen);
        AssertScreenIsUpToDate();
    }

    private void UseSettings()
    {
        // From the panel to the full settings.
        Click("AppearanceButton");
        Click("AllSettingsButton");
        ManagedWindow window = Desktop.Manager.Active!;
        Assert.Equal("settings", window.AppId);
        Save("settings-appearance");
        Click("accent-Teal");
        Save("settings-teal");
        AssertScreenIsUpToDate();
        Click("theme-Contrast");
        Save("settings-contrast");
        Click("theme-Day");
        Click("accent-Orange");
        Save("settings-day");
        Click("theme-Night");
        Click("accent-Sail");

        // The scene behind the window and the samples in it.
        Click("wallpaper");
        Click("scene-Waves");
        Save("settings-wallpaper");
        Assert.Equal(WallpaperScene.Waves, _test.Context.Backdrop!.Scene);
        AssertScreenIsUpToDate();
        SavePicture("/Home/anna/Documents/sea.png");
        Click("picture");
        Type("~/Documents/sea.png");
        Click("picture-ok");
        WaitUntil(() => _test.Context.Backdrop is { Picture: not null });
        Save("settings-picture");
        Assert.Empty(Desktop.Notifications.Items);

        // The same without typing.
        Click("scene-Moon");
        Click("picture-choose");
        WaitUntil(() => Root.Picker is { Items.Count: > 0 });
        Click("pick-sea.png");
        WaitUntil(() => Root.Picker!.Preview is not null);
        Save("picker");
        AssertScreenIsUpToDate();
        Click("AcceptButton");
        WaitUntil(() => _test.Context.Backdrop is { Picture: not null });
        Assert.Null(Root.Picker);
        Click("scene-Moon");
        Save("settings-moon");
        Click("scene-Sails");

        // The search leads to a line, also in another language.
        Click("SearchBox", window);
        Type("часовой");
        Save("settings-search");
        Press(Key.Enter);
        Assert.Equal("clock", Settings.Selected.Id);
        Save("settings-found");
        Press(Key.A, KeyModifiers.Control);
        Press(Key.Back);
        Assert.False(Settings.IsSearching);

        // An administrator allows it once for several changes.
        Click("UnlockButton");
        Root.Dialog!.Name = "root";
        Click("PasswordBox");
        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => Settings.IsUnlocked);
        Click("More", window);
        Click("More", window);
        WaitUntil(() => _test.Volume.System.Settings["time.zone-minutes"] == 120);
        Save("settings-clock");

        foreach (string section in Settings.Sections.Select(section => section.Id).ToArray())
        {
            Settings.Show(section);
            Host.RunUntilIdle(400);
            Save($"settings-page-{section}");
        }

        AssertScreenIsUpToDate();
        Press(Key.W, KeyModifiers.Alt);
        Settings.Show("wallpaper");
        Run();
        Save("settings-maximized");
        Press(Key.S, KeyModifiers.Alt);
        Click("LanguageButton");
        Click("language-RU");
        Settings.Show("users");
        Run();
        Save("settings-russian");
        Click("language-EN");
        Click("LanguageButton");
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
        Assert.Null(Root.GrantedBy);
        _test.Volume.System.Settings.Set("time.zone-minutes", 0);
    }

    private void UseFilesAndEditor()
    {
        _test.Volume.WriteFile("/Home/anna/tide.sail", "# The tide\nfor hour in 1 2 3; do\n    echo \"hour $hour\" # up\ndone\n");
        _test.Volume.WriteFile("/Home/anna/notes.txt", "one\ntwo\n");
        OpenFromMenu("files");
        ManagedWindow window = Desktop.Manager.Active!;
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false });
        Save("files");
        AssertScreenIsUpToDate();

        // With the mouse: select, copy, paste, delete, look into the trash.
        Click("file-notes.txt");
        Click("CopyButton");
        Click("PasteButton");
        WaitUntil(() => File.Exists(_test.Volume.Directory + "/Home/anna/notes (2).txt"));
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false });
        Click("file-notes (2).txt");
        Press(Key.Delete);
        WaitUntil(() => !File.Exists(_test.Volume.Directory + "/Home/anna/notes (2).txt"));
        Click("place-trash");
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: 1 });
        Save("files-trash");
        Click("file-notes (2).txt");
        Click("RestoreButton");
        WaitUntil(() => File.Exists(_test.Volume.Directory + "/Home/anna/notes (2).txt"));

        // With the keyboard: another tab, the search, the context menu.
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, IsEmpty: true });
        Press(Key.T, KeyModifiers.Control);
        Assert.Equal(2, Content<FilesViewModel>().Tabs.Count);
        Click("place-home");
        Click("FindBox", window);
        Type("TIDE");
        Press(Key.Enter);
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: 1 });
        Save("files-search");
        PixelRect item = MoveTo("file-tide.sail");
        Host.Input.SetRightButton(true);
        Host.Input.SetRightButton(false);
        Run();
        Save("files-menu");
        Press(Key.Escape);
        ClickAt(item.Center.X, item.Center.Y);
        ClickAt(item.Center.X, item.Center.Y);

        // A double click opens the editor; the file has colours.
        WaitUntil(() => Desktop.Manager.Active?.AppId == "editor" && Content<EditorViewModel>().Document.Lines.Count == 5);
        Save("editor");

        // The button shows the files of the folder; nobody has to type a path.
        Click("OpenButton", Desktop.Manager.Active);
        WaitUntil(() => Root.Picker is not null);
        Press(Key.Escape);
        WaitUntil(() => Root.Picker is null);
        AssertScreenIsUpToDate();
        Press(Key.End, KeyModifiers.Control);
        Type("echo done");
        Press(Key.Enter);
        Type("ж");
        Press(Key.A, KeyModifiers.Control);
        Save("editor-selected");
        Press(Key.C, KeyModifiers.Control);
        Press(Key.End);
        Press(Key.V, KeyModifiers.Control);
        Assert.Equal(11, Content<EditorViewModel>().Document.Lines.Count);
        Press(Key.Z, KeyModifiers.Control);
        Press(Key.F, KeyModifiers.Control);
        Type("echo");
        Press(Key.Enter);
        Assert.Equal("echo", Content<EditorViewModel>().Document.SelectedText);
        Save("editor-find");
        Press(Key.Escape);
        Press(Key.S, KeyModifiers.Control);
        WaitUntil(() => _test.Volume.ReadFile("/Home/anna/tide.sail").EndsWith("echo done\nж", StringComparison.Ordinal));

        // After a slow frame many keys come at once. What follows the key of the menu belongs into its search.
        int length = Content<EditorViewModel>().Document.Text.Length;
        Host.Input.PressKey(Key.LWin);
        foreach (char character in "calcul")
        {
            Host.Input.PressKey(Key.None, text: character.ToString());
        }

        Host.Input.PressKey(Key.Enter);
        Run();
        Assert.Equal("calculator", Desktop.Manager.Active?.AppId);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Equal(length, Content<EditorViewModel>().Document.Text.Length);

        // The same with the mouse: the menu closes, and a click at once behind it means the text, not the menu.
        PixelRect code = BoundsOf("Code", Desktop.Manager.Active);
        Press(Key.Home, KeyModifiers.Control);
        Host.Input.PressKey(Key.LWin);
        Host.Input.PressKey(Key.Escape);
        Host.Input.MovePointer(code.X + 300, code.Y + 30);
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);
        Run();
        Assert.Equal(1, Content<EditorViewModel>().Document.Row);

        // Closing asks only when there is something to lose.
        Type("x");
        Press(Key.Q, KeyModifiers.Alt);
        Save("editor-question");
        Assert.NotNull(Root.Dialog);
        Press(Key.Enter);
        WaitUntil(() => Desktop.Manager.Active?.AppId == "files");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);

        // A picture of the screen, with the key and from the menu.
        Press(Key.P, KeyModifiers.Alt);
        WaitUntil(() => Desktop.Notifications.UnreadCount == 1);
        _test.Volume.Clock.Advance(TimeSpan.FromSeconds(1));
        Press(Key.LWin);
        Type("screensh");
        Press(Key.Enter);
        WaitUntil(() => Desktop.Notifications.UnreadCount == 2);
        Assert.Equal(2, Directory.GetFiles(_test.Volume.Directory + "/Home/anna/Documents", "screen *.png").Length);
        Assert.All(Desktop.Notifications.Items, item => Assert.Contains("/Home/anna/Documents/screen 2026", item.Text, StringComparison.Ordinal));
        Desktop.Notifications.Clear();
        Desktop.Toasts.Clear();

        // The pictures: the one of the settings is still there.
        OpenFromMenu("files");
        Click("place-documents");
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: > 0 });
        Click("file-sea.png");
        Press(Key.Enter);
        WaitUntil(() => Desktop.Manager.Active?.AppId == "images" && Content<ImagesViewModel>().HasPicture);
        Press(Key.Up);
        Press(Key.Up);
        Assert.Equal(2, Content<ImagesViewModel>().Zoom);
        Press(Key.Left);
        WaitUntil(() => Content<ImagesViewModel>() is { Picture.PixelSize.Width: 1280 });
        Save("images");
        Press(Key.Q, KeyModifiers.Alt);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    private void UseTerminal()
    {
        OpenFromMenu("terminal");
        WaitForTerminal("anna ~>");
        Type("echo ahoy | tr a-z A-Z; read tide.sail");
        Press(Key.Enter);
        WaitForTerminal("\nAHOY\n");
        WaitForTerminal("echo done");
        Type("cd Doc");
        Press(Key.Tab);
        Press(Key.Enter);
        WaitForTerminal("anna ~/Documents>");
        Save("terminal");
        AssertScreenIsUpToDate();

        // More lines than fit, and back to them with the wheel; the window gets another size meanwhile.
        Type("seq 100");
        Press(Key.Enter);
        WaitForTerminal("\n100\n");
        Press(Key.W, KeyModifiers.Alt);
        MoveTo("AddTabButton");
        Host.Input.MovePointer(600, 400);
        Host.Input.Scroll(5);
        Run();
        Save("terminal-scrolled");
        Press(Key.S, KeyModifiers.Alt);

        // A program that draws, in a second tab, and an endless one that Ctrl+C ends.
        Click("AddTabButton");
        WaitForTerminal("anna ~>");
        Type("textedit notes.txt");
        Press(Key.Enter);
        WaitForTerminal("Ctrl+S save");
        Save("terminal-editor");
        Press(Key.Q, KeyModifiers.Control);
        Type("while true; do n=1; done");
        Press(Key.Enter);
        WaitUntil(() => Terminal.Session.IsBusy);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.NotNull(Root.Dialog);
        Press(Key.Escape);
        Press(Key.C, KeyModifiers.Control);
        WaitForTerminal("Interrupted.");

        // Copy with the mouse, paste with the keyboard.
        Drag(300, 180, 420, 180, release: true);
        Type("exit");
        Press(Key.Enter);
        WaitUntil(() => Content<TerminalViewModel>().Tabs.Count == 1);
        Type("exit");
        Press(Key.Enter);
        WaitUntil(() => Desktop.Windows.Count == 0);
        Assert.DoesNotContain(_test.Context.Runtime.Processes.Processes, process => process.Name == "terminal");
    }

    private void UseSmallApplications()
    {
        OpenFromMenu("calculator");
        Type("2^10+sqrt(2)");
        Click("4", Desktop.Manager.Active);
        Press(Key.Back);
        Press(Key.Enter);
        Save("calculator");
        Assert.Equal("1025.41421356237", Content<CalculatorViewModel>().Expression);
        Type("9-2");
        Press(Key.Enter);
        Type("*3");
        Assert.Equal("7*3", Content<CalculatorViewModel>().Expression);
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("task manager");
        for (int i = 0; i < 12; i++)
        {
            Monitor.Refresh();
            _test.Probe.Uptime += TimeSpan.FromSeconds(1);
            _test.Probe.BusyTime += TimeSpan.FromMilliseconds(80 * (i % 7));
        }

        Run();
        Save("monitor");
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("disks");
        WaitUntil(() => Content<DisksViewModel>() is { IsBusy: false, Directories.Count: > 0 });
        Save("disks");
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("event log");
        Save("log-denied");
        Click("AllowButton");
        Type("root");
        Press(Key.Tab);
        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => Content<LogViewModel>().Rows.Count > 0);
        Save("log");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    private void UseTimeMachine()
    {
        // Hours go by here, and the desktop must not lock itself meanwhile.
        int lockMinutes = _test.Volume.System.Settings["desktop.lock-minutes"];
        _test.Volume.System.Settings.Set("desktop.lock-minutes", 0);

        // A day of work with a text, a directory and the settings of the desktop.
        var anna = Desktop.Session.Identity;
        FileService files = _test.Volume.System.Files;
        SailPath log = SailPath.Parse("/Home/anna/Documents/ship log.txt");
        string[] lines = [.. Enumerable.Range(1, 30).Select(number => $"Day {number}: wind from the west, {number % 7} knots")];
        files.WriteAllBytes(anna, log, Encoding.UTF8.GetBytes(string.Join('\n', lines)));
        _test.Volume.Clock.Advance(TimeSpan.FromHours(9));
        lines[11] = "Day 12: storm, all sails down";
        files.WriteAllBytes(anna, log, Encoding.UTF8.GetBytes(string.Join('\n', lines.Append("Day 31: land in sight"))));
        _test.Volume.System.TimeMachine.Snapshot(anna, "before the harbour");
        _test.Volume.Clock.Advance(TimeSpan.FromHours(20));
        files.WriteAllBytes(anna, log, "Nothing happened."u8);
        files.Delete(anna, SailPath.Parse("/Home/anna/notes.txt"));

        // The needle is at the end; Left goes back, the mouse goes anywhere.
        OpenFromMenu("time machine");
        ManagedWindow window = Desktop.Manager.Active!;
        WaitUntil(() => Time.Entries.Count > 0);
        int now = Time.SelectedIndex;
        Assert.Equal("Now", Time.MomentText);
        Assert.DoesNotContain(Time.Entries, entry => entry.Name == "notes.txt");
        Press(Key.Left);
        WaitUntil(() => Time.Entries.Any(entry => entry.Name == "notes.txt"));
        Assert.Equal(now - 1, Time.SelectedIndex);
        Click("past-notes.txt", window);
        WaitUntil(() => Time.Differences.Count == 2);
        Click("RestorePastButton", window);
        WaitUntil(() => Time.IsIdle && File.Exists(_test.Volume.Directory + "/Home/anna/notes.txt"));
        Assert.Equal("one\ntwo\n", _test.Volume.ReadFile("/Home/anna/notes.txt"));
        Click("UndoButton", window);
        WaitUntil(() => Time.IsIdle && !File.Exists(_test.Volume.Directory + "/Home/anna/notes.txt"));

        // The comparison of a longer text.
        ClickMark(window, Time.Marks.ToList().FindLastIndex(mark => mark.IsSnapshot));
        WaitUntil(() => Time.StepText.Contains("before the harbour", StringComparison.Ordinal));
        Click("past-Documents", window);
        ClickAgain();
        WaitUntil(() => Time.Entries.Any(entry => entry.Name == "ship log.txt"));
        Click("past-ship log.txt", window);
        WaitUntil(() => Time.Differences.Count == 32);
        Save("timemachine");
        AssertScreenIsUpToDate();
        ClickAgain();
        WaitUntil(() => Time is { ShowsVersions: true, Versions.Count: 3 });
        WaitUntil(() => Time.CanRestore);

        // The needle is at the version of the snapshot, and the keys go to the timeline.
        Assert.Equal(1, Time.SelectedIndex);
        Press(Key.Left);
        Press(Key.Right);
        WaitUntil(() => Time is { CanRestore: true, SelectedIndex: 1 });
        Save("timemachine-versions");
        Assert.Equal("ship log.txt", Time.WindowTitle);
        Click("RestorePastButton", window);
        WaitUntil(() => Time.IsIdle && _test.Volume.ReadFile("/Home/anna/Documents/ship log.txt").EndsWith("land in sight", StringComparison.Ordinal));

        // The settings: the theme goes back with the desktop around it.
        DesktopTheme theme = Desktop.Preferences.Theme;
        DesktopTheme other = theme == DesktopTheme.Day ? DesktopTheme.Night : DesktopTheme.Day;
        _test.Volume.Clock.Advance(TimeSpan.FromHours(1));
        Desktop.Change(Desktop.Preferences with { Theme = other });
        WaitUntil(() => _test.Volume.ReadFile("/Home/anna/.desktop").Contains($"theme={other}", StringComparison.OrdinalIgnoreCase));
        Click("SettingsTab", window);
        WaitUntil(() => Time.StepText.Contains("desktop settings", StringComparison.Ordinal));
        Click("TimeBand", window);
        ClickMark(window, Time.Marks.Count - 2);
        WaitUntil(() => Time.HasOwnSettings);
        Save("timemachine-settings");
        AssertScreenIsUpToDate();
        Click("RestoreOwnButton", window);
        WaitUntil(() => Desktop.Preferences.Theme == theme);
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
        Desktop.Notifications.Clear();
        Desktop.Toasts.Clear();
        _test.Volume.System.Settings.Set("desktop.lock-minutes", lockMinutes);
    }

    private void UseSheets()
    {
        OpenFromMenu("spreadsheet");
        ManagedWindow window = Desktop.Manager.Active!;
        var sheet = Content<SheetViewModel>();

        // Typing begins in the cell; Tab and Enter go on to the next one.
        foreach (string text in new[] { "Cargo", "Tons", "Price", "Total" })
        {
            Type(text);
            Press(Key.Tab);
        }

        Assert.Equal("E1", sheet.CursorText);
        foreach (string row in new[] { "Oranges|12|350", "Sailcloth|3.5|1200", "Tar|8|95", "Rope|2|410" })
        {
            Press(Key.Down);
            Press(Key.Home);
            foreach (string text in row.Split('|'))
            {
                Type(text);
                Press(Key.Tab);
            }
        }

        // A formula with the mouse, and filled down.
        ClickCell(3, 1);
        Type("=");
        ClickCell(1, 1);
        Type("*");
        ClickCell(2, 1);
        Assert.Equal("=B2*C2", sheet.EditText);
        Save("sheet-formula");
        Press(Key.Enter);
        ClickCell(3, 1);
        Press(Key.Down, KeyModifiers.Shift);
        Press(Key.Down, KeyModifiers.Shift);
        Press(Key.Down, KeyModifiers.Shift);
        Click("FillButton", window);
        Click("SumButton", window);
        Assert.Equal("9980", sheet.Sheet.GetValue(new CellAddress(3, 5)).Text);
        ClickCell(0, 1);
        PixelRect from = CellBounds(0, 1);
        PixelRect to = CellBounds(3, 4);
        Drag(from.Center.X, from.Center.Y, to.Center.X, to.Center.Y, release: true);
        Assert.Equal("A2:D5", sheet.Selection.ToString());
        Click("SortUpButton", window);
        Assert.Equal("Oranges Rope Sailcloth Tar", string.Join(' ', Enumerable.Range(1, 4).Select(row => sheet.Sheet.GetText(new CellAddress(0, row)))));
        Save("sheet");
        AssertScreenIsUpToDate();

        // The names of rows and columns stay while the cells scroll.
        ClickCell(0, 0);
        Press(Key.PageDown);
        Press(Key.PageDown);
        Press(Key.PageDown);
        Save("sheet-scrolled");
        AssertScreenIsUpToDate();
        Press(Key.Home, KeyModifiers.Control);

        Click("FileBox", window);
        Type("~/Documents/cargo");
        Press(Key.S, KeyModifiers.Control);
        WaitUntil(() => sheet.WindowTitle == "cargo.csv");
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);

        PixelRect CellBounds(int column, int row)
        {
            SheetGrid grid = Host.View.GetVisualDescendants().OfType<SheetGrid>().Single();
            Avalonia.Matrix toWindow = grid.TransformToVisual(Host.View)!.Value;
            return PixelRect.FromRect(grid.GetBounds(new CellAddress(column, row)).TransformToAABB(toWindow), Host.Scaling);
        }

        void ClickCell(int column, int row)
        {
            PixelRect bounds = CellBounds(column, row);
            ClickAt(bounds.Center.X, bounds.Center.Y);
        }
    }

    private void UsePaint()
    {
        OpenFromMenu("paint");
        ManagedWindow window = Desktop.Manager.Active!;
        var paint = Content<PaintViewModel>();
        PixelRect paper = BoundsOf("Surface", window);

        // A boat: the sea, the hull, two sails and the sun.
        Click("tool-Rectangle", window);
        Click("color-0D47A1", window);
        Drag(paper.X + 10, paper.Y + 300, paper.X + 700, paper.Y + 380, release: true);
        Click("tool-Fill", window);
        ClickAt(paper.X + 300, paper.Y + 340);
        Click("tool-Line", window);
        Click("color-68217A", window);
        Drag(paper.X + 340, paper.Y + 290, paper.X + 340, paper.Y + 60, release: true);
        Drag(paper.X + 330, paper.Y + 70, paper.X + 220, paper.Y + 280, release: true);
        Drag(paper.X + 220, paper.Y + 280, paper.X + 330, paper.Y + 280, release: true);
        Click("tool-Fill", window);
        Click("color-C084FC", window);
        ClickAt(paper.X + 310, paper.Y + 250);
        Click("tool-Ellipse", window);
        Click("color-F5B56B", window);
        Drag(paper.X + 560, paper.Y + 40, paper.X + 640, paper.Y + 120, release: true);
        Click("tool-Brush", window);
        Click("ThickerButton", window);
        Drag(paper.X + 60, paper.Y + 240, paper.X + 180, paper.Y + 200, release: true);
        Save("paint");
        AssertScreenIsUpToDate();
        Assert.Equal(unchecked((int)0xFF0D47A1), paint.Picture[300, 340]);
        Assert.Equal(unchecked((int)0xFFC084FC), paint.Picture[310, 250]);

        Click("tool-Picker", window);
        ClickAt(paper.X + 300, paper.Y + 340);
        Assert.Equal(unchecked((int)0xFF0D47A1), paint.Color);
        Press(Key.Z, KeyModifiers.Control);
        Assert.True(paint.CanRedo);
        Press(Key.Y, KeyModifiers.Control);
        int[] painted = paint.Picture.Pixels.ToArray();
        Click("FileBox", window);
        Type("~/Documents/boat");
        Click("SaveButton", window);
        WaitUntil(() => paint.WindowTitle == "boat.png");
        Click("NewButton", window);
        Assert.Equal(Picture.White, paint.Picture[300, 340]);
        Click("FileBox", window);
        Type("~/Documents/boat.png");
        Press(Key.Enter);
        WaitUntil(() => paint.WindowTitle == "boat.png");
        Assert.True(paint.Picture.Pixels.SequenceEqual(painted));
        Click("ZoomInButton", window);
        Click("ZoomInButton", window);
        Save("paint-zoomed");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    private void UsePlanners()
    {
        OpenFromMenu("notes");
        var notes = Content<NotesViewModel>();
        WaitUntil(() => _test.Log[^1] == "notes loaded");
        Click("FirstNoteButton");
        WaitUntil(() => notes.HasSelected);
        Type("Before the storm");
        Press(Key.Enter);
        Type("Reef the sails, close the hatches.");
        WaitUntil(() => _test.Log.Contains("notes saved"));
        Press(Key.N, KeyModifiers.Control);
        WaitUntil(() => notes.Notes.Count == 2);
        Type("Ports: Genoa, Venice");
        Save("notes");
        AssertScreenIsUpToDate();
        Click("note-1.txt");
        Assert.StartsWith("Before the storm\n", notes.Text.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Press(Key.Q, KeyModifiers.Alt);
        WaitUntil(() => Desktop.Windows.Count == 0);
        Assert.Equal("Ports: Genoa, Venice", _test.Volume.ReadFile("/Home/anna/Notes/note-2.txt"));

        OpenFromMenu("calendar");
        var calendar = Content<CalendarViewModel>();
        DateOnly today = calendar.TodayDate;
        Click("EntryBox");
        Type("Regatta");
        Click("TimeBox");
        Type("14:30");
        Press(Key.Enter);
        WaitUntil(() => calendar.Entries.Count == 1);
        Click($"day-{today.AddDays(3):yyyy-MM-dd}");
        Click("EntryBox");
        Type("Paint the hull");
        Click("RepetitionButton");
        Click("RepetitionButton");
        Click("AddEntryButton");
        WaitUntil(() => calendar.Entries.Count == 1);
        Save("calendar");
        AssertScreenIsUpToDate();
        Click("NextMonth");
        Assert.Equal(today.AddDays(3).AddMonths(1), calendar.Selected);
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("clock");
        var clock = Content<ClockViewModel>();
        Assert.Equal("clock", Desktop.Manager.Active?.AppId);
        Save("clock");
        Click("AlarmsTabButton");
        Click("AlarmTimeBox");
        Type("6:45");
        Click("AlarmTextBox");
        Type("Watch");
        Click("on-Saturday");
        Click("on-Sunday");
        Click("AddAlarmButton");
        WaitUntil(() => clock.Alarms.Count == 1);
        Save("clock-alarms");
        Click("alarm-0");
        WaitUntil(() => !clock.Alarms[0].IsOn);
        Click("TimersTabButton");
        Click("timer-5");
        Click("timer-15");
        Assert.Equal(2, clock.Timers.Count);
        Save("clock-timers");
        Click("StopwatchTabButton");
        Click("StartButton");
        _test.Volume.Clock.Advance(TimeSpan.FromSeconds(12.3));
        Click("LapButton");
        Click("StartButton");
        Assert.Equal("00:12.3", clock.StopwatchText);
        Save("clock-stopwatch");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    private void UsePlayer()
    {
        WriteTone("/Home/anna/Documents/horn.wav", 12);
        WriteTone("/Home/anna/Documents/bell.wav", 6);
        OpenFromMenu("files");
        Click("place-documents");
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: > 0 });
        Click("file-horn.wav");
        Press(Key.Enter);
        WaitUntil(() => Desktop.Manager.Active?.AppId == "player" && Content<PlayerViewModel>() is { IsPlaying: true });
        var player = Content<PlayerViewModel>();
        PixelRect wave = BoundsOf("Wave", Desktop.Manager.Active);
        ClickAt(wave.X + (wave.Width / 4), wave.Center.Y);
        Assert.InRange(player.Progress, 0.24, 0.26);
        Save("player");
        AssertScreenIsUpToDate();
        Press(Key.Space);
        WaitUntil(() => _test.Context.Runtime.Sound.Current is null);
        Press(Key.Right);
        WaitUntil(() => player is { IsPlaying: true, Title: "bell" });
        Click("ShuffleButton");
        Click("RepeatButton");
        Assert.True(player is { Shuffles: true, Repeats: true });
        Press(Key.Q, KeyModifiers.Alt);
        Press(Key.Q, KeyModifiers.Alt);
        WaitUntil(() => _test.Context.Runtime.Sound.Current is null);
        Assert.Empty(Desktop.Windows);
    }

    private void UseBrowser()
    {
        using var server = new WebServer();
        string words = string.Concat(Enumerable.Repeat("The wind blows over the <i>wide sea</i>, and the boat goes on towards the <b>white cliffs</b>. ", 12));
        server.Add("/boats.html", $$"""
            <!DOCTYPE html><html><head><title>Boats of the north</title><link rel=stylesheet href=/boats.css>
            <style>.fact { border-left: 4px solid var(--sail); background: #F3E8F7; padding: 10px 16px; margin: 16px 0 }</style></head>
            <body><nav class=menu><a href=/>Home</a><a href=/boats.html>Boats</a><a href=/harbours.html>Harbours</a><a href=/about.html>About</a></nav>
            <main><h1>Boats of the north</h1><p>{{words}}</p><img src=/picture.png alt="A picture" width=300>
            <div class=fact>A <code>ketch</code> has two masts, see <a href="/harbours.html">where they rest</a>. Water: H<sub>2</sub>O, 10 m<sup>2</sup>.</div>
            <table class=list><tr><th>Boat<th>Length<th>Masts<tr><td>Sloop<td>9 m<td>1<tr><td>Ketch<td>14 m<td>2<tr><td>Парусник «Мир»<td>110 m<td>3</table>
            <h2 id=history>History</h2><ol><li>Rafts<li>Longships<ul><li>of oak</ul><li>Clippers</ol><p>{{words}}</p><p>{{words}}</p>
            <pre>if (wind > 20)
                reef(sail);</pre></main><footer>Not a part of the text</footer></body></html>
            """, "Content-Type: text/html; charset=utf-8");
        server.Add("/boats.css", """
            :root { --sail: #68217A } body { margin: 0; color: #202023; background: #FDFCFA } main { max-width: 760px; margin: 0 auto; padding: 8px 24px }
            .menu { display: flex; background: var(--sail); padding: 12px 24px } .menu a { color: white; text-decoration: none }
            h1 { color: var(--sail); border-bottom: 1px solid #D8CCDD } .list { width: 100% } .list td, .list th { border: 1px solid #D8CCDD; padding: 6px 10px; text-align: left }
            .list th { background: #EFE7F2 } @media print { main { display: none } }
            """, "Content-Type: text/css");

        // As slow as in the kernel: the page has to take the keys although it comes long after Enter.
        server.SlowDown("/boats.css", TimeSpan.FromMilliseconds(400));
        server.Add("/harbours.html", "<title>Harbours</title><h1>Harbours</h1><p>Quiet water.", "Content-Type: text/html");
        SavePicture("/Home/anna/Documents/page.png");
        server.Add("/picture.png", _test.Volume.System.Files.ReadAllBytes(Desktop.Session.Identity, SailPath.Parse("/Home/anna/Documents/page.png")), "Content-Type: image/png");

        OpenFromMenu("browser");
        Save("browser-start");
        Click("AddressBox");
        Type(server["/boats.html"].AbsoluteUri);
        Press(Key.Enter);
        var browser = Content<BrowserViewModel>();
        BrowserTabViewModel tab = browser.Tab!;
        WaitUntil(() => tab.Layout?.Fragments.Any(static fragment => fragment.Picture is not null) == true && !tab.IsLoading);
        Save("browser-page");
        AssertScreenIsUpToDate();

        // Nothing leaves the page, and a wheel moves it.
        Assert.All(tab.Layout!.Fragments, fragment => Assert.True(fragment.X >= 0 && fragment.X + fragment.Width <= tab.Layout.Width + 1));
        ScrollViewer scroller = Host.View.GetVisualDescendants().OfType<ScrollViewer>().Single(static viewer => viewer.Name == "PageScroller");
        Press(Key.PageDown);
        Assert.True(scroller.Offset.Y > 200);
        AssertScreenIsUpToDate();
        Press(Key.Home);

        Press(Key.F, KeyModifiers.Control);
        Type("wide sea");
        Assert.Equal(36, tab.Matches.Count);
        Press(Key.Enter);
        Assert.Equal("2 / 36", tab.FindResult);
        Save("browser-find");
        Press(Key.Escape);
        Assert.Empty(tab.Matches);

        Click("ReadButton");
        WaitUntil(() => tab.IsReading && tab.Paper != 0xFFFDFCFA);
        Save("browser-reading");
        Assert.DoesNotContain("Not a part", tab.Layout!.GetText(), StringComparison.Ordinal);
        Click("ReadButton");
        WaitUntil(() => tab.Paper == 0xFFFDFCFA);
        Click("BookmarkButton");
        WaitUntil(() => tab.IsBookmarked);

        // A link, and the way back.
        PageFragment link = tab.Layout!.Fragments.First(static fragment => fragment.Text == "Harbours");
        PixelRect page = BoundsOf("Page", Desktop.Manager.Active);
        Host.Input.MovePointer(page.X + (int)(link.X + 5), page.Y + (int)(link.Y - scroller.Offset.Y + 5));
        Run();
        Assert.EndsWith("/harbours.html", tab.Target, StringComparison.Ordinal);
        ClickAt(page.X + (int)(link.X + 5), page.Y + (int)(link.Y - scroller.Offset.Y + 5));
        WaitUntil(() => tab.Title == "Harbours" && !tab.IsLoading);
        Click("BackButton");
        WaitUntil(() => tab.Title == "Boats of the north" && !tab.IsLoading && tab.HasPage);

        // The page has the keys again, or no shortcut would work.
        Press(Key.L, KeyModifiers.Control);
        Assert.True(Host.View.GetVisualDescendants().OfType<TextBox>().Single(static box => box.Name == "AddressBox").IsFocused);

        Click("AddTabButton");
        WaitUntil(() => browser.HasBookmarks && browser.HasVisits);
        Save("browser-bookmarks");
        Click("AddressBox");
        Type(server["/nowhere"].AbsoluteUri);
        Press(Key.Enter);
        WaitUntil(() => browser.Tab!.Error is not null);
        Save("browser-error");
        Press(Key.Q, KeyModifiers.Alt);

        server.Add("/boat.iso", new byte[900_000], "ETag: \"1\"");
        server.SlowDown("/boat.iso", TimeSpan.FromMilliseconds(20));
        OpenFromMenu("downloads");
        Click("DownloadAddress");
        Type(server["/boat.iso"].AbsoluteUri);
        Press(Key.Enter);
        var downloads = Content<DownloadsViewModel>();
        WaitUntil(() => downloads.Items is [{ Percent: > 20 }]);
        Click("PauseDownload");
        WaitUntil(() => downloads.Items[0].CanResume);
        Save("downloads-paused");
        server.SlowDown("/boat.iso", TimeSpan.Zero);
        Click("ResumeDownload");
        WaitUntil(() => downloads.Items[0].IsDone);
        Save("downloads-done");
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    /// <summary>A page with fields and a script, used as somebody would use it.</summary>
    private void UseForms()
    {
        using var server = new WebServer();
        server.Add("/order", """
            <!DOCTYPE html><html><head><title>Order</title><style>body { font-family: sans-serif; background: #F4F6FB } form { max-width: 560px; margin: 0 auto; background: white; border: 1px solid #D0D4E0; padding: 16px 24px }
            #send { background: #68217A; color: white; border: 1px solid #68217A } .done { color: #1B7F3B; font-weight: bold }</style></head><body>
            <form action=/sent method=post><h1>Order a boat</h1><p><label for=name>Name</label> <input id=name name=name placeholder="Your name" required> <input type=password name=secret size=10>
            <p><select id=kind name=kind><option value=s>Sloop<option value=k>Ketch<option value=y>Yawl</select> <label><input type=checkbox id=crew name=crew> With a crew</label>
            <label><input type=radio name=sail value=w checked> White</label> <label><input type=radio id=red name=sail value=r> Red</label>
            <p><textarea id=note name=note rows=3 cols=40>Please hurry</textarea><p id=price>Price: 100</p><p><button id=send>Send</button> <button type=button disabled>Later</button> <button type=button id=ask>Help</button></form>
            <script>
            const $ = id => document.getElementById(id), show = () => { $('price').textContent = 'Price: ' + (100 + $('kind').selectedIndex * 50 + ($('crew').checked ? 25 : 0)) + ' for ' + $('name').value; $('price').className = 'done' };
            for (const id of ['name', 'kind', 'crew']) $(id).addEventListener('input', show);
            $('ask').onclick = () => { $('ask').textContent = confirm('Do you need help?') ? 'Help is coming' : 'Alone' };
            </script></body></html>
            """, "Content-Type: text/html; charset=utf-8");
        server.Add("/sent", "<title>Sent</title><h1>Thank you", "Content-Type: text/html", "Set-Cookie: order=1");

        OpenFromMenu("browser");
        Click("AddressBox");
        Type(server["/order"].AbsoluteUri);
        Press(Key.Enter);
        BrowserTabViewModel tab = Content<BrowserViewModel>().Tab!;
        WaitUntil(() => tab is { Title: "Order", IsLoading: false, Runtime.IsIdle: true });
        Save("form-page");

        // Without a name nothing is sent, and the field gets the keys.
        ClickOn("send");
        WaitUntil(() => Fields().Any(static box => box.IsFocused));
        Save("form-wrong");
        Assert.Single(server.Requests);
        Type("Anna");
        WaitUntil(() => tab.Layout!.GetText().Contains("Price: 100 for Anna", StringComparison.Ordinal));
        ClickOn("crew");
        ClickOn("red");
        WaitUntil(() => tab.Layout!.GetText().Contains("Price: 125 for Anna", StringComparison.Ordinal));

        ComboBox kinds = Host.View.GetVisualDescendants().OfType<ComboBox>().Single(static box => box.Classes.Contains("page"));
        ClickOn("kind");
        WaitUntil(() => kinds.IsDropDownOpen);
        Save("form-list");
        Press(Key.Down);
        Press(Key.Enter);
        WaitUntil(() => tab.Layout!.GetText().Contains("Price: 175 for Anna", StringComparison.Ordinal));
        AssertScreenIsUpToDate();

        ClickOn("ask");
        WaitUntil(() => tab.Question is not null);
        Save("form-question");
        Click("PageQuestionYes");
        WaitUntil(() => tab.Layout!.Controls.Any(static button => button.Text == "Help is coming"));
        ClickOn("note");
        WaitUntil(() => Fields().Any(static box => box is { IsFocused: true, AcceptsReturn: true }));
        Press(Key.End);
        Type("!");
        Save("form-filled");

        // Enter in a line sends the form too.
        ClickOn("name");
        WaitUntil(() => Fields().Any(static box => box is { IsFocused: true, AcceptsReturn: false }));
        Press(Key.Enter);
        WaitUntil(() => tab is { Title: "Sent", IsLoading: false });
        Assert.EndsWith("name=Anna&secret=&kind=k&crew=on&sail=r&note=Please+hurry%21", server.Requests.Last(), StringComparison.Ordinal);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);

        IEnumerable<TextBox> Fields() => Host.View.GetVisualDescendants().OfType<TextBox>().Where(static box => box.Classes.Contains("page"));

        void ClickOn(string id)
        {
            WaitUntil(() => tab.Runtime!.IsIdle);
            PageFragment fragment = tab.Layout!.Controls.Single(button => button.Control!.Node["id"] == id);
            PixelRect page = BoundsOf("Page", Desktop.Manager.Active);
            ScrollViewer scroller = Host.View.GetVisualDescendants().OfType<ScrollViewer>().Single(static viewer => viewer.Name == "PageScroller");
            ClickAt(page.X + (int)(fragment.X + (fragment.Width / 2)), page.Y + (int)(fragment.Y - scroller.Offset.Y + (fragment.Height / 2)));
        }
    }

    /// <summary>Installs programs from their files and works with them.</summary>
    private void UsePackages()
    {
        PackageManager packages = _test.Context.Runtime.Packages;
        SailPath home = Desktop.Session.Account.HomeDirectory;
        foreach ((string template, string name) in new[] { ("app", "things"), ("game", "bricks"), ("command", "words") })
        {
            packages.Pack(Desktop.Session, packages.Create(Desktop.Session, home, name, template));
        }

        FileEntry file = _test.Volume.System.Files.GetEntry(Desktop.Session.Identity, home.Combine("things-1.0.sailpkg"));
        Desktop.OpenFile(file);
        WaitUntil(() => Content<PackagesViewModel>().IsNew);
        Save("package-install");
        Click("InstallPackage");
        WaitUntil(() => Content<PackagesViewModel>().Selected?.Title == "Things");
        Content<PackagesViewModel>().Open(home.Combine("words-1.0.sailpkg"));
        WaitUntil(() => Content<PackagesViewModel>().IsNew);
        Click("InstallPackage");
        WaitUntil(() => Content<PackagesViewModel>().Items.Count == 2);
        Save("packages");
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("things");
        var things = Content<PackageAppViewModel>();
        WaitUntil(() => things.Root is not null && things.IsIdle && Host.View.GetVisualDescendants().OfType<TextBox>().Any(static box => box.IsFocused));
        Type("Paint the boat");
        Press(Key.Enter);
        WaitUntil(() => things.IsIdle && Host.View.GetVisualDescendants().OfType<CheckBox>().Any(static box => box.Content as string == "Paint the boat"));
        Type("Buy a rope");
        Press(Key.Enter);
        WaitUntil(() => things.IsIdle && Host.View.GetVisualDescendants().OfType<CheckBox>().Count() == 2);
        CheckBox first = Host.View.GetVisualDescendants().OfType<CheckBox>().First();
        Click(AutomationProperties.GetAutomationId(first)!);
        WaitUntil(() => things.IsIdle && Host.View.GetVisualDescendants().OfType<TextBlock>().Any(static text => text.Text == "1 of 2 left"));
        Save("package-app");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);

        packages.Install(Desktop.Session, packages.Read(Desktop.Session, home.Combine("bricks-1.0.sailpkg")), []);
        WaitUntil(() => Desktop.Apps.Any(static app => app.Id == "package-bricks"));
        OpenFromMenu("bricks");
        var game = Content<PackageAppViewModel>();
        WaitUntil(() => game.Root?.Shapes.Count > 0);
        Press(Key.Space);
        WaitUntil(() => game.Root!.Shapes.Count > 30);
        Save("package-game");

        // It wants to beep and may not: that is a line in its window, and the game goes on.
        WaitUntil(() => game.Message is not null);
        Assert.Contains("not allowed", game.Message, StringComparison.Ordinal);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    private void PlugInSticks()
    {
        using var stick = new FakeStick("KINGSTON");
        using var disc = new FakeStick("HOLIDAYS 2026", MediaKind.Disc, "cdrom0p0");
        File.WriteAllText(Path.Combine(stick.Directory, "report.txt"), "all is well");
        Directory.CreateDirectory(Path.Combine(stick.Directory, "Music"));
        VolumeManager volumes = _test.Context.Runtime.Volumes;
        _test.Disks.Sticks.AddRange([stick, disc]);
        volumes.Refresh();
        OpenFromMenu("files");
        WaitUntil(() => Content<FilesViewModel>().Volumes.Count == 2);
        Click("volume-KINGSTON");
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: 2 });
        Save("files-stick");
        AssertScreenIsUpToDate();

        // A large copy from the stick shows how far it is.
        File.WriteAllBytes(Path.Combine(stick.Directory, "film.bin"), new byte[150_000_000]);
        Click("ReloadButton");
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false, Items.Count: 3 });
        Click("file-film.bin");
        Click("CopyButton");
        Click("place-home");
        Click("PasteButton");
        WaitUntil(() => Content<FilesViewModel>().Transfers is [{ Percent: > 0 }]);
        Save("files-copying");
        Content<FilesViewModel>().Transfers.FirstOrDefault()?.CancelCommand.Execute(null);
        WaitUntil(() => _test.Context.Runtime.System.Transfers.Running.Count == 0);
        WaitUntil(() => Content<FilesViewModel>().Folder is { IsBusy: false });
        Click("eject-KINGSTON");
        WaitUntil(() => !stick.IsMounted);
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("settings");
        Settings.Show("sound");
        Run();
        Save("settings-sound-cards");
        Press(Key.Q, KeyModifiers.Alt);
        OpenFromMenu("disks");
        WaitUntil(() => Content<DisksViewModel>() is { IsBusy: false, Disks.Count: > 2 });
        Host.Input.MovePointer(640, 400);
        for (int i = 0; i < 10; i++)
        {
            Host.Input.Scroll(-5);
        }

        Run();
        Save("disks-stick");
        Click("format-usb0");
        WaitUntil(() => Root.Dialog is { RequiredInput: null });
        Run();
        Save("disks-name");
        Type("Music");
        Press(Key.Enter);
        WaitUntil(() => Root.Dialog is { RequiredInput: "usb0" });
        Run();
        Save("disks-format");
        Type("usb0");
        Press(Key.Enter);
        WaitUntil(() => _test.Disks.Formatted is not null);
        Assert.Equal(("usb0", MediaFormat.Fat, "MUSIC"), _test.Disks.Formatted);
        WaitUntil(() => Content<DisksViewModel>() is { IsBusy: false });
        Press(Key.Q, KeyModifiers.Alt);
        OpenFromMenu("settings");
        Settings.Show("devices");
        Run();
        Save("settings-devices");
        Press(Key.Q, KeyModifiers.Alt);
        _test.Disks.Sticks.Clear();
        volumes.Refresh();
        Assert.Empty(Desktop.Windows);
    }

    private void LetOthersIn()
    {
        // The usual ports may be in use on this machine.
        SystemRuntime runtime = _test.Context.Runtime;
        runtime.System.Settings.Set("remote.web-port", GetFreePort());
        runtime.System.Settings.Set("remote.telnet-port", GetFreePort());
        runtime.NetworkControl.RequestAddress();
        OpenFromMenu("settings");
        Settings.Show("remote");
        Run();
        Save("remote-off");
        Click("UnlockButton");
        Root.Dialog!.Name = "root";
        Click("PasswordBox");
        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => Settings.IsUnlocked);
        RemoteServer web = runtime.RemoteServers.Single(static server => server.Protocol == RemoteProtocol.Web);
        ((ToggleRow)Settings.Selected.Rows[2]).IsOn = true;
        WaitUntil(() => web.Port > 0);

        // Telnet asks whether one really wants it, and does nothing after a no.
        ((ToggleRow)Settings.Selected.Rows[4]).IsOn = true;
        WaitUntil(() => Root.Dialog is not null);
        Save("remote-telnet-warning");
        Press(Key.Escape);
        WaitUntil(() => Root.Dialog is null);
        Assert.False(runtime.Services.IsRunning("telnet"));

        using var handler = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) => runtime.Certificate.Fingerprint!.Replace(":", "", StringComparison.Ordinal)
                == certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256),
        };
        using var browser = new HttpClient(handler) { BaseAddress = new Uri($"https://127.0.0.1:{web.Port}") };
        Task<HttpResponseMessage> login = Task.Run(() => browser.PostAsync(
            "/login", new FormUrlEncodedContent(new Dictionary<string, string> { ["name"] = "anna", ["password"] = TemporarySystem.AnnaPassword })));
        WaitUntil(() => login.IsCompleted && Desktop.HasRemote);
        WaitUntil(() => Settings.Selected.Rows.OfType<ButtonRow>().Any());
        Save("remote-connected");
        AssertScreenIsUpToDate();
        Host.Input.MovePointer(720, 500);
        for (int i = 0; i < 12; i++)
        {
            Host.Input.Scroll(-5);
        }

        Run();
        Save("remote-connected-below");

        Click("RemoteButton");
        Save("remote-panel");
        Click($"panel-disconnect-{runtime.Remote.Connections[0].Id}");
        WaitUntil(() => !Desktop.HasRemote && runtime.Remote.Connections.Count == 0);
        Press(Key.Escape);
        ((ToggleRow)Settings.Selected.Rows[2]).IsOn = false;
        WaitUntil(() => !runtime.Services.IsRunning("web"));
        WorkInABrowser(runtime);
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
    }

    /// <summary>The desktop on another machine shows the same pixels, and what is done there happens here.</summary>
    private void WorkInABrowser(SystemRuntime runtime)
    {
        runtime.System.Settings.Set("remote.desktop-port", GetFreePort());
        RemoteServer server = runtime.RemoteServers.Single(static server => server.Protocol == RemoteProtocol.Desktop);
        ((ToggleRow)Settings.Selected.Rows[0]).IsOn = true;
        WaitUntil(() => server.Port > 0);
        var remote = new RemoteDesktop(Host, runtime.Screen);
        remote.Open(new DesktopPreferences());

        Task<DesktopBrowser> opening = Task.Run(() => DesktopBrowser.OpenAsync(server.Port, runtime.Certificate.Fingerprint!, "anna", TemporarySystem.AnnaPassword));
        Follow(opening);
        using DesktopBrowser browser = opening.Result;
        See(() => browser.Screen.Pixels.AsSpan().SequenceEqual(Host.Frame.Pixels.AsSpan(0, Host.Frame.Width * Host.Frame.Height)));

        Do(browser.SendKeyAsync("MetaLeft"));
        foreach (char letter in "calc")
        {
            Do(browser.SendKeyAsync($"Key{char.ToUpperInvariant(letter)}", letter.ToString()));
        }

        Do(browser.SendKeyAsync("Enter"));
        WaitFor(() => Desktop.Windows.Any(static window => window.Content is CalculatorViewModel));
        Do(browser.SendClipboardAsync("6*7"));
        Do(browser.SendKeyAsync("KeyV", "", modifiers: 2));
        WaitFor(() => Content<CalculatorViewModel>().Expression == "6*7");
        Do(browser.SendKeyAsync("KeyA", "", modifiers: 2));
        Do(browser.SendKeyAsync("KeyC", "", modifiers: 2));
        See(() => browser.Clipboard == "6*7");
        See(() => browser.Screen.Pixels.AsSpan().SequenceEqual(Host.Frame.Pixels.AsSpan(0, Host.Frame.Width * Host.Frame.Height)));
        Save("remote-browser");

        Do(browser.SendKeyAsync("KeyQ", "", modifiers: 4));
        WaitFor(() => Desktop.Windows.All(static window => window.Content is not CalculatorViewModel));
        Click("RemoteButton");
        Click($"panel-disconnect-{runtime.Remote.Connections.Single().Id}");
        WaitFor(() => !runtime.Screen.IsWatched && !Desktop.HasRemote);
        Press(Key.Escape);
        remote.Close();
        ((ToggleRow)Settings.Selected.Rows[0]).IsOn = false;
        WaitUntil(() => !runtime.Services.IsRunning("desktop"));

        void Do(Task sending) => Follow(sending);

        void See(Func<bool> condition) => Follow(browser.ReadUntilAsync(condition));

        void Follow(Task task)
        {
            WaitFor(() => task.IsCompleted);
            task.GetAwaiter().GetResult();
        }

        void WaitFor(Func<bool> condition) => WaitUntil(() =>
        {
            remote.Update();
            return condition();
        });
    }

    private static int GetFreePort()
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        return ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    }

    private void PlayGames()
    {
        OpenFromMenu("snake");
        var snake = Content<SnakeViewModel>();
        Press(Key.Up);
        int row = snake.Game.Head.Row;
        WaitUntil(() => snake.Game.Head.Row < row);
        Press(Key.P);
        Save("snake");
        AssertScreenIsUpToDate();
        snake.StartNew();
        Run();

        // The menu takes the keys, so the game waits.
        Press(Key.LWin);
        Assert.True(snake.IsPaused);
        Press(Key.Escape);
        Tap(Key.Space);
        Assert.True(snake.IsRunning);
        WaitUntil(() => snake.IsOver);
        Save("snake-over");
        Press(Key.Enter);
        Assert.False(snake.IsOver);
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("tetris");
        var tetris = Content<TetrisViewModel>();
        foreach (int columns in new[] { -4, 4, -2, 2, 0, -3, 3, 1 })
        {
            Tap(Key.Up);
            for (int i = 0; i < Math.Abs(columns); i++)
            {
                Tap(columns < 0 ? Key.Left : Key.Right);
            }

            Tap(Key.Space);
        }

        Assert.True(tetris.Game.Score > 100);
        Tap(Key.P);
        Assert.True(tetris.IsPaused);
        Save("tetris");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("tic-tac");
        var crosses = Content<TicTacToeViewModel>();
        while (!crosses.IsOver)
        {
            int field = crosses.Game.Board.Index().First(pair => pair.Item == ' ').Index;
            Rect bounds = Host.View.GetVisualDescendants().OfType<TicTacToeBoard>().Single().GetBounds(field % 3, field / 3);
            ClickOnBoard<TicTacToeBoard>(bounds.Center);
        }

        Save("tictactoe");
        Click("level-1");
        Assert.False(crosses.IsOver);
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("2048");
        var doubling = Content<DoublingViewModel>();
        for (int i = 0; i < 60 && !doubling.IsOver; i++)
        {
            Press((i % 4) switch { 0 => Key.Left, 1 => Key.Down, 2 => Key.Right, _ => i % 12 == 11 ? Key.Up : Key.Down });
        }

        Assert.True(doubling.Game.Score > 0);
        Save("2048");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);

        OpenFromMenu("minesweeper");
        var mines = Content<MineViewModel>();
        Click("level-1");
        ClickOnBoard<MineBoard>(Host.View.GetVisualDescendants().OfType<MineBoard>().Single().GetBounds(8, 8).Center);
        Assert.True(mines.Game.IsStarted);
        Core.Games.Cell mine = Enumerable.Range(0, 256).Select(index => new Core.Games.Cell(index % 16, index / 16)).First(mines.Game.HasMine);
        Rect place = Host.View.GetVisualDescendants().OfType<MineBoard>().Single().GetBounds(mine.Column, mine.Row);
        PixelRect board = BoundsOf("Board", Desktop.Manager.Active);
        Host.Input.MovePointer(board.X + (int)(place.Center.X * Host.Scaling), board.Y + (int)(place.Center.Y * Host.Scaling));
        Host.Input.SetRightButton(true);
        Host.Input.SetRightButton(false);
        Run();
        Assert.True(mines.Game.HasFlag(mine));
        Save("minesweeper");
        AssertScreenIsUpToDate();
        Host.Input.SetRightButton(true);
        Host.Input.SetRightButton(false);
        ClickOnBoard<MineBoard>(place.Center);
        Assert.Equal("Game over", mines.Headline);
        Save("minesweeper-over");
        Press(Key.Q, KeyModifiers.Alt);
        Assert.Empty(Desktop.Windows);
        Assert.NotEmpty(_test.Context.Runtime.Scores.GetBest(Desktop.Session, "tetris"));
    }

    private void ClickOnBoard<T>(Avalonia.Point place)
        where T : Control
    {
        PixelRect board = BoundsOf("Board", Desktop.Manager.Active);
        ClickAt(board.X + (int)(place.X * Host.Scaling), board.Y + (int)(place.Y * Host.Scaling));
        Assert.IsType<T>(Host.View.GetVisualDescendants().OfType<T>().Single());
    }

    /// <summary>A tone that swells and fades several times.</summary>
    private void WriteTone(string path, int seconds)
    {
        const int Rate = 8000;
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write("RIFF"u8);
            writer.Write(36 + (2 * seconds * Rate));
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(Rate);
            writer.Write(2 * Rate);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write("data"u8);
            writer.Write(2 * seconds * Rate);
            for (int i = 0; i < seconds * Rate; i++)
            {
                double time = (double)i / Rate;
                writer.Write((short)(Math.Sin(time * 2 * Math.PI * 220) * Math.Abs(Math.Sin(time * 1.3) * Math.Cos(time * 0.31)) * 28000));
            }
        }

        File.WriteAllBytes(_test.Volume.Directory + path, stream.ToArray());
    }

    private TimeMachineViewModel Time => Content<TimeMachineViewModel>();

    private void ClickMark(ManagedWindow window, int index)
    {
        PixelRect band = BoundsOf("TimeBand", window);
        Avalonia.Point place = Host.View.GetVisualDescendants().OfType<Timeline>().Single().PointOf(index);
        ClickAt(band.X + (int)(place.X * Host.Scaling), band.Y + (int)(place.Y * Host.Scaling));
        Assert.Equal(index, Time.SelectedIndex);
    }

    /// <summary>The second half of a double click.</summary>
    private void ClickAgain()
    {
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);
        Run();
    }

    private MonitorViewModel Monitor => Content<MonitorViewModel>();

    private TerminalTab Terminal => (TerminalTab)Content<TerminalViewModel>().Current!;

    private T Content<T>() => Desktop.Windows.Where(window => window.Window == Desktop.Manager.Active).Select(window => window.Content).OfType<T>().Single();

    private void OpenFromMenu(string search)
    {
        int count = Desktop.Windows.Count;
        Press(Key.LWin);
        Type(search);
        Press(Key.Enter);
        Assert.Equal(count + 1, Desktop.Windows.Count);
    }

    private void WaitForTerminal(string text)
    {
        long end = Environment.TickCount64 + 30_000;
        while (!Shown().Contains(text, StringComparison.Ordinal))
        {
            Assert.True(Environment.TickCount64 < end, $"'{text}' is missing in:\n{Shown()}");
            Host.RunUntilIdle(50);
        }

        Run();

        string Shown() => Terminal.Screen.GetText((0, 0), (Terminal.Screen.LineCount, 0));
    }

    private void UseGallery()
    {
        Press(Key.LWin);
        Type("rend");
        Press(Key.Enter);
        ManagedWindow gallery = Desktop.Manager.Active!;
        Assert.Equal("gallery", gallery.AppId);
        Press(Key.W, KeyModifiers.Alt);
        Save("gallery");

        // Popups are part of the only window.
        Click("PortBox");
        Save("gallery-list");
        Press(Key.Down);
        Press(Key.Enter);
        Assert.Contains("gallery port=Venezia", _test.Log);
        Click("MenuButton", within: gallery);
        Press(Key.Enter);
        Assert.Contains("gallery choice=raise", _test.Log);

        // The clipboard.
        Click("SourceBox");
        Type("жé");
        Press(Key.A, KeyModifiers.Control);
        Press(Key.C, KeyModifiers.Control);
        Click("TargetBox");
        Press(Key.V, KeyModifiers.Control);
        Assert.Contains("gallery pasted 2 letters, same=True", _test.Log);

        PointerShape text = Host.PointerShape;
        MoveTo("HandArea");
        Assert.NotSame(text, Host.PointerShape);

        // Two animated places far apart must not redraw everything between them.
        Click("AnimationSwitch");
        MoveTo("SourceBox");
        long pixels = _sink.LastChange.Sum(rect => (long)rect.Width * rect.Height);
        Assert.InRange(pixels, 1, 100_000);
        Click("AnimationSwitch");
        AssertScreenIsUpToDate();
        Press(Key.Q, KeyModifiers.Alt);
    }

    private void AskAnAdministrator()
    {
        _test.Context.Runtime.Services.Start("network");
        WaitUntil(() => _test.Network.GetStatus().Address is not null);

        // Anna needs somebody else, and her own password does not help.
        Click("NetworkButton");
        Save("panel-network");
        Click("NetworkToggle");
        Save("approval");
        Assert.True(Root.Dialog?.NeedsAccount);
        Type("anna");
        Press(Key.Tab);
        Type(TemporarySystem.AnnaPassword);
        Press(Key.Enter);
        WaitUntil(() => Root.Dialog is { IsBusy: false, Message: not null });
        Assert.True(_test.Context.Runtime.Services.IsRunning("network"));

        // The shortcuts of the desktop do not work behind a question.
        Press(Key.LWin);
        Assert.Null(Desktop.Menu);
        Root.Dialog!.Name = "root";
        Click("PasswordBox");
        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => !_test.Context.Runtime.Services.IsRunning("network"));
        WaitUntil(() => _test.Network.GetStatus().Address is null);
        Assert.Null(Root.Dialog);
        Click("NetworkButton");
    }

    private void FillTheScreen()
    {
        Click("about");
        Save("about");
        Click("LicensesButton");
        Save("about-licenses");
        Click("LicensesButton");
        ManagedWindow window = Desktop.Manager.Active!;
        Press(Key.F11);
        Save("full-screen");
        Assert.Equal(new WindowBounds(0, 0, 1280, 800), Desktop.Manager.GetBounds(window));
        Assert.False(Desktop.HasBars);
        AssertScreenIsUpToDate();

        // The mouse brings the title bar back, the menu the bars.
        Host.Input.MovePointer(600, 0);
        Run();
        Save("full-screen-title");
        Assert.True(Desktop.Windows[^1].HasTitle);
        Host.Input.MovePointer(600, 300);
        Run();
        Assert.False(Desktop.Windows[^1].HasTitle);
        Press(Key.LWin);
        Assert.True(Desktop.HasBars);
        Press(Key.Escape);
        Press(Key.F11);
        Assert.True(Desktop.HasBars);
        Assert.Equal(WindowPlacement.Normal, window.Placement);
        AssertScreenIsUpToDate();

        // The page of the developer opens in the browser.
        Click("SiteLink");
        Assert.Equal("browser", Desktop.Manager.Active?.AppId);
        Press(Key.Q, KeyModifiers.Alt);
        Press(Key.Q, KeyModifiers.Alt);

        // Another resolution, and back.
        _test.ScreenResized = _sink.Resize;
        Resize(1600, 900);
        Save("resolution-1600");
        AssertScreenIsUpToDate();
        Assert.Equal(1600, Desktop.Manager.Screen.Width);
        Resize(1280, 800);
        AssertScreenIsUpToDate();
        Assert.Empty(Desktop.Windows);
    }

    private void Resize(int width, int height)
    {
        _test.SetScreenSize(width, height);
        Run();
        Assert.Equal((width, height), (Host.Frame.Width, Host.Frame.Height));
    }

    /// <summary>The first screen of a computer that has started from the disc.</summary>
    private void SetUpADisk()
    {
        using var live = new TestDesktop(withUsers: false, isLive: true);
        var root = new RootViewModel(live.Context);
        Host.Show(new RootView { DataContext = root });
        Run();
        Save("setup");
        Click("RussianButton");
        Save("setup-russian");
        Click("EnglishButton");
        Click("TypedBox");
        Type("sata1");
        Save("setup-typed");
        Press(Key.Enter);
        WaitUntil(() => root.Setup is { IsDone: true });
        Save("setup-done");
        Assert.Equal("sata1", live.Disks.SetUpDisk);
        Click("RestartButton");
        WaitUntil(() => live.PowerCall == "restart");
    }

    private void LockAndLeave()
    {
        Click("about");
        Press(Key.L, KeyModifiers.Alt);
        Save("locked");
        Assert.NotNull(Root.Lock);
        Press(Key.Q, KeyModifiers.Alt);
        Press(Key.LWin);
        Assert.Single(Desktop.Windows);
        Assert.Null(Desktop.Menu);

        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => Root.Lock is { IsBusy: false, Message: not null });
        Assert.Equal("Wrong password.", Root.Lock?.Message);
        Type(TemporarySystem.AnnaPassword);
        Press(Key.Enter);
        WaitUntil(() => Root.Lock is null);
        Assert.Single(Desktop.Windows);

        Click("SessionButton");
        Click("LogOutButton");
        Save("question");
        Press(Key.Escape);
        Assert.NotNull(Root.Desktop);
        Click("SessionButton");
        Click("LogOutButton");
        Click("AcceptButton");
        WaitUntil(() => Root.SignIn is not null);
        Assert.Empty(_test.Context.Runtime.Sessions.Entries);

        // The next user starts with an own desktop and may switch the network off without a password.
        Type("root");
        Press(Key.Tab);
        Type(TemporarySystem.AdminPassword);
        Press(Key.Enter);
        WaitUntil(() => Root.Desktop is not null);
        Assert.Empty(Desktop.Windows);
        Assert.Equal(InterfaceLanguage.English, Desktop.Preferences.Language);
        Click("NetworkButton");
        Click("NetworkToggle");
        Assert.False(Root.Dialog?.NeedsAccount);
        Press(Key.Enter);
        WaitUntil(() => _test.Context.Runtime.Services.IsRunning("network"));

        // An account that is switched off loses its desktop at once.
        _test.Volume.System.Users.Create("second", "a longer password", isAdministrator: true);
        _test.Volume.System.Users.SetDisabled("root", isDisabled: true);
        WaitUntil(() => Root.SignIn is not null);
        Save("login-end");
        AssertScreenIsUpToDate();
        _test.Context.Runtime.Services.Stop("network");
    }

    private SettingsViewModel Settings => Desktop.Windows.Select(window => window.Content).OfType<SettingsViewModel>().Single();

    /// <summary>A picture of another shape than the screen, in the home directory of a user.</summary>
    private void SavePicture(string path)
    {
        var picture = new PixelBuffer(300, 300);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                picture.Row(y)[x] = unchecked((int)0xFF000000) | (x * 255 / 300 << 16) | (y * 255 / 300 << 8) | 0x60;
            }
        }

        using var file = new MemoryStream();
        PngEncoder.Encode(picture, file);
        _test.Volume.System.Files.WriteAllBytes(Desktop.Session.Identity, SailPath.Parse(path), file.ToArray());
    }

    private void Run() => Host.RunUntilIdle();

    private void WaitUntil(Func<bool> condition)
    {
        long end = Environment.TickCount64 + 30_000;
        while (!condition())
        {
            Assert.True(Environment.TickCount64 < end, "It did not happen in time.");
            Host.RunUntilIdle(50);
        }

        Run();
    }

    /// <summary>A key in a game that goes on by itself: waiting until nothing happens would take forever.</summary>
    private void Tap(Key key)
    {
        Host.Input.PressKey(key);
        Host.RunUntilIdle(20);
    }

    private void Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
    {
        Host.Input.PressKey(key, modifiers);
        Run();
    }

    private void Type(string text)
    {
        foreach (char character in text)
        {
            Host.Input.PressKey(Key.None, text: character.ToString());
        }

        Run();
    }

    private void Click(string name, ManagedWindow? within = null)
    {
        PixelRect bounds = MoveTo(name, within);
        ClickAt(bounds.Center.X, bounds.Center.Y);
    }

    private void ClickIn(ManagedWindow window, string name) => Click(name, window);

    private void ClickAt(int x, int y)
    {
        Host.Input.MovePointer(x, y);
        Host.Input.SetLeftButton(true);
        Host.Input.SetLeftButton(false);
        Run();
    }

    private void Drag(int fromX, int fromY, int toX, int toY, bool release)
    {
        Host.Input.MovePointer(fromX, fromY);
        Host.Input.SetLeftButton(true);
        Host.Input.MovePointer((fromX + toX) / 2, (fromY + toY) / 2);
        Run();
        Host.Input.MovePointer(toX, toY);
        if (release)
        {
            Host.Input.SetLeftButton(false);
        }

        Run();
    }

    private PixelRect MoveTo(string name, ManagedWindow? within = null)
    {
        PixelRect bounds = BoundsOf(name, within);
        Host.Input.MovePointer(bounds.Center.X, bounds.Center.Y);
        Run();
        return bounds;
    }

    /// <summary>Finds a control by its name or, in lists, by its automation id. It has to be visible.</summary>
    private PixelRect BoundsOf(string name, ManagedWindow? within)
    {
        Visual top = Host.View;
        Visual root = within is null ? top : top.GetVisualDescendants().OfType<Desktop.Windows.WindowFrame>()
            .Single(frame => frame.DataContext is Desktop.Windows.WindowViewModel window && window.Window == within);
        Control control = root.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(control => (control.Name == name || AutomationProperties.GetAutomationId(control) == name) && control.IsEffectivelyVisible)
            ?? throw new InvalidOperationException($"'{name}' cannot be seen.");
        Matrix toWindow = control.TransformToVisual(top)!.Value;
        return PixelRect.FromRect(new Rect(control.Bounds.Size).TransformToAABB(toWindow), Host.Scaling);
    }

    /// <summary>The backend must report everything it has drawn, otherwise old pixels stay on the screen.</summary>
    private void AssertScreenIsUpToDate() => Assert.True(Host.Frame.Pixels.AsSpan().SequenceEqual(_sink.Shown.Pixels), "The screen shows old pixels.");

    /// <summary>For a look at the result after the test run: bin/.../screens.</summary>
    private void Save(string name)
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "screens");
        Directory.CreateDirectory(directory);

        // Making the files takes longer than drawing the screen, so it happens next to the test.
        PixelBuffer frame = Host.Frame;
        var copy = new PixelBuffer(frame.Width, frame.Height);
        frame.Pixels.AsSpan(0, copy.Pixels.Length).CopyTo(copy.Pixels);
        _pictures.Add(Task.Run(() =>
        {
            using FileStream file = File.Create(Path.Combine(directory, name + ".png"));
            PngEncoder.Encode(copy, file);
        }));
    }
}
