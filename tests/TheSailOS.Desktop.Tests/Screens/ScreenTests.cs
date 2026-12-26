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
using TheSailOS.Core.Input;
using TheSailOS.Core.Preferences;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Windowing;
using TheSailOS.Desktop.Apps.Calculator;
using TheSailOS.Desktop.Apps.Disks;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.Images;
using TheSailOS.Desktop.Apps.Events;
using TheSailOS.Desktop.Apps.Monitor;
using TheSailOS.Desktop.Apps.Terminal;
using TheSailOS.Desktop.Apps.TimeTravel;
using TheSailOS.Desktop.Controls;
using TheSailOS.Desktop.Settings;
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
        UseGallery();
        AskAnAdministrator();
        LockAndLeave();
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
        long end = Environment.TickCount64 + 10_000;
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
        long end = Environment.TickCount64 + 10_000;
        while (!condition())
        {
            Assert.True(Environment.TickCount64 < end, "It did not happen in time.");
            Host.RunUntilIdle(50);
        }

        Run();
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
