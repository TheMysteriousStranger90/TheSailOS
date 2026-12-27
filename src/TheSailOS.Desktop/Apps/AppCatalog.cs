using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Apps.Calculator;
using TheSailOS.Desktop.Apps.Clock;
using TheSailOS.Desktop.Apps.Disks;
using TheSailOS.Desktop.Apps.Downloads;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.Games;
using TheSailOS.Desktop.Apps.Images;
using TheSailOS.Desktop.Apps.Events;
using TheSailOS.Desktop.Apps.Monitor;
using TheSailOS.Desktop.Apps.Notes;
using TheSailOS.Desktop.Apps.Packages;
using TheSailOS.Desktop.Apps.Paint;
using TheSailOS.Desktop.Apps.Planner;
using TheSailOS.Desktop.Apps.Player;
using TheSailOS.Desktop.Apps.Sheets;
using TheSailOS.Desktop.Apps.Terminal;
using TheSailOS.Desktop.Apps.TimeTravel;
using TheSailOS.Desktop.Settings;

namespace TheSailOS.Desktop.Apps;

/// <summary>The applications. This is the only place where they are registered.</summary>
public static class AppCatalog
{
    public const string SettingsId = "settings";

    public static IReadOnlyList<AppDefinition> All { get; } =
    [
        new("files", "Folder", static texts => texts.Apps.Files, static texts => texts.Apps.FilesHint,
            static desktop => new FilesViewModel(desktop), 900, 560),
        new("browser", "Globe", static texts => texts.Apps.Browser, static texts => texts.Apps.BrowserHint,
            static desktop => new BrowserViewModel(desktop), 1040, 620, IsPinned: false),
        new("terminal", "Console", static texts => texts.Apps.Terminal, static texts => texts.Apps.TerminalHint,
            static desktop => new TerminalViewModel(desktop), 760, 500),
        new("editor", "Editor", static texts => texts.Apps.Editor, static texts => texts.Apps.EditorHint,
            static desktop => new EditorViewModel(desktop), 860, 560),
        new("monitor", "Graph", static texts => texts.Apps.Monitor, static texts => texts.Apps.MonitorHint,
            static desktop => new MonitorViewModel(desktop), 820, 560),
        new("calculator", "Calculator", static texts => texts.Apps.Calculator, static texts => texts.Apps.CalculatorHint,
            static desktop => new CalculatorViewModel(desktop.Context), 580, 440),
        new(SettingsId, "Settings", static texts => texts.Settings.Title, static texts => texts.Settings.Hint,
            static desktop => new SettingsViewModel(desktop), 960, 600),
        new("notes", "Note", static texts => texts.Apps.NotesApp, static texts => texts.Apps.NotesHint,
            static desktop => new NotesViewModel(desktop), 760, 520, IsPinned: false),
        new("calendar", "Calendar", static texts => texts.Apps.CalendarApp, static texts => texts.Apps.CalendarHint,
            static desktop => new CalendarViewModel(desktop), 940, 600, IsPinned: false),
        new("clock", "Clock", static texts => texts.Apps.ClockApp, static texts => texts.Apps.ClockHint,
            static desktop => new ClockViewModel(desktop), 480, 520, IsPinned: false),
        new("sheets", "Table", static texts => texts.Apps.Sheets, static texts => texts.Apps.SheetsHint,
            static desktop => new SheetViewModel(desktop), 940, 580, IsPinned: false),
        new("paint", "Paint", static texts => texts.Apps.Paint, static texts => texts.Apps.PaintHint,
            static desktop => new PaintViewModel(desktop), 980, 620, IsPinned: false),
        new("player", "Music", static texts => texts.Apps.Player, static texts => texts.Apps.PlayerHint,
            static desktop => new PlayerViewModel(desktop), 640, 540, IsPinned: false),
        new("downloads", "Download", static texts => texts.Apps.DownloadsApp, static texts => texts.Apps.DownloadsHint,
            static desktop => new DownloadsViewModel(desktop), 700, 460, IsPinned: false),
        new("packages", "Package", static texts => texts.Apps.PackagesApp, static texts => texts.Apps.PackagesHint,
            static desktop => new PackagesViewModel(desktop), 820, 520, IsPinned: false),
        new("timemachine", "History", static texts => texts.Apps.TimeMachine, static texts => texts.Apps.TimeMachineHint,
            static desktop => new TimeMachineViewModel(desktop), 960, 620, IsPinned: false),
        new("images", "Picture", static texts => texts.Apps.Images, static texts => texts.Apps.ImagesHint,
            static desktop => new ImagesViewModel(desktop), 820, 580, IsPinned: false),
        new("disks", "Disk", static texts => texts.Apps.DisksApp, static texts => texts.Apps.DisksHint,
            static desktop => new DisksViewModel(desktop), 680, 580, IsPinned: false),
        new("log", "Log", static texts => texts.Apps.Log, static texts => texts.Apps.LogHint,
            static desktop => new LogViewModel(desktop), 920, 560, IsPinned: false),
        new("snake", "Snake", static texts => texts.Apps.Snake, static texts => texts.Apps.SnakeHint,
            static desktop => new SnakeViewModel(desktop), 820, 540, IsPinned: false),
        new("tetris", "Blocks", static texts => texts.Apps.Tetris, static texts => texts.Apps.TetrisHint,
            static desktop => new TetrisViewModel(desktop), 680, 620, IsPinned: false),
        new("tictactoe", "Cross", static texts => texts.Apps.TicTacToe, static texts => texts.Apps.TicTacToeHint,
            static desktop => new TicTacToeViewModel(desktop), 660, 460, IsPinned: false),
        new("2048", "Tiles", static texts => texts.Apps.Doubling, static texts => texts.Apps.DoublingHint,
            static desktop => new DoublingViewModel(desktop), 680, 480, IsPinned: false),
        new("minesweeper", "Mine", static texts => texts.Apps.Mines, static texts => texts.Apps.MinesHint,
            static desktop => new MineViewModel(desktop), 960, 520, IsPinned: false),
        new("about", "Info", static texts => texts.About, static texts => texts.AboutHint,
            static desktop => new AboutViewModel(desktop.Context, desktop.Session.UserName, desktop.OpenAddress), 620, 580, IsPinned: false),
        new("shortcuts", "Keyboard", static texts => texts.Shortcuts, static texts => texts.ShortcutsHint,
            static desktop => new ShortcutsViewModel(desktop.Context), 620, 480, IsPinned: false),
        new("gallery", "Picture", static texts => texts.Gallery, static texts => texts.GalleryHint,
            static desktop => new GalleryViewModel(desktop.Context.Host.Log), 900, 560, IsPinned: false),
    ];

    public static AppDefinition? Find(string id) => All.FirstOrDefault(app => app.Id == id);
}
