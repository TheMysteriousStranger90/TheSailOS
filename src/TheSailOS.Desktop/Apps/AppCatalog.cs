namespace TheSailOS.Desktop.Apps;

/// <summary>The applications. This is the only place where they are registered.</summary>
public static class AppCatalog
{
    public static IReadOnlyList<AppDefinition> All { get; } =
    [
        new("about", "Info", static texts => texts.About, static texts => texts.AboutHint,
            static (context, user) => new AboutViewModel(context, user), 520, 400),
        new("shortcuts", "Keyboard", static texts => texts.Shortcuts, static texts => texts.ShortcutsHint,
            static (context, _) => new ShortcutsViewModel(context), 620, 480),
        new("gallery", "Picture", static texts => texts.Gallery, static texts => texts.GalleryHint,
            static (context, _) => new GalleryViewModel(context.Host.Log), 900, 560, IsPinned: false),
    ];

    public static AppDefinition? Find(string id) => All.FirstOrDefault(app => app.Id == id);
}
