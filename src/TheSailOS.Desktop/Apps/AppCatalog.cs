using TheSailOS.Desktop.Apps.Calculator;
using TheSailOS.Desktop.Apps.Disks;
using TheSailOS.Desktop.Apps.Editor;
using TheSailOS.Desktop.Apps.Files;
using TheSailOS.Desktop.Apps.Images;
using TheSailOS.Desktop.Apps.Events;
using TheSailOS.Desktop.Apps.Monitor;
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
        new("timemachine", "History", static texts => texts.Apps.TimeMachine, static texts => texts.Apps.TimeMachineHint,
            static desktop => new TimeMachineViewModel(desktop), 960, 620, IsPinned: false),
        new("images", "Picture", static texts => texts.Apps.Images, static texts => texts.Apps.ImagesHint,
            static desktop => new ImagesViewModel(desktop), 820, 580, IsPinned: false),
        new("disks", "Disk", static texts => texts.Apps.DisksApp, static texts => texts.Apps.DisksHint,
            static desktop => new DisksViewModel(desktop), 680, 580, IsPinned: false),
        new("log", "Log", static texts => texts.Apps.Log, static texts => texts.Apps.LogHint,
            static desktop => new LogViewModel(desktop), 920, 560, IsPinned: false),
        new("about", "Info", static texts => texts.About, static texts => texts.AboutHint,
            static desktop => new AboutViewModel(desktop.Context, desktop.Session.UserName), 520, 400, IsPinned: false),
        new("shortcuts", "Keyboard", static texts => texts.Shortcuts, static texts => texts.ShortcutsHint,
            static desktop => new ShortcutsViewModel(desktop.Context), 620, 480, IsPinned: false),
        new("gallery", "Picture", static texts => texts.Gallery, static texts => texts.GalleryHint,
            static desktop => new GalleryViewModel(desktop.Context.Host.Log), 900, 560, IsPinned: false),
    ];

    public static AppDefinition? Find(string id) => All.FirstOrDefault(app => app.Id == id);
}
