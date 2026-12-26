using TheSailOS.Desktop.Settings;

namespace TheSailOS.Desktop.Apps;

/// <summary>The applications. This is the only place where they are registered.</summary>
public static class AppCatalog
{
    public const string SettingsId = "settings";

    public static IReadOnlyList<AppDefinition> All { get; } =
    [
        new("about", "Info", static texts => texts.About, static texts => texts.AboutHint,
            static desktop => new AboutViewModel(desktop.Context, desktop.Session.UserName), 520, 400),
        new("shortcuts", "Keyboard", static texts => texts.Shortcuts, static texts => texts.ShortcutsHint,
            static desktop => new ShortcutsViewModel(desktop.Context), 620, 480),
        new(SettingsId, "Settings", static texts => texts.Settings.Title, static texts => texts.Settings.Hint,
            static desktop => new SettingsViewModel(desktop), 960, 600),
        new("gallery", "Picture", static texts => texts.Gallery, static texts => texts.GalleryHint,
            static desktop => new GalleryViewModel(desktop.Context.Host.Log), 900, 560, IsPinned: false),
    ];

    public static AppDefinition? Find(string id) => All.FirstOrDefault(app => app.Id == id);
}
