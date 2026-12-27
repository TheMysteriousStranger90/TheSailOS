using TheSailOS.Core.Packages;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>Makes applications of the desktop out of the packages of its user.</summary>
internal sealed class PackageCatalog
{
    private const string Prefix = "package-";

    /// <summary>Icons that a package may name. Another word gives the usual one.</summary>
    private const string UsualIcon = "Package";

    private Dictionary<string, (PackageManifest Manifest, AppDefinition App)> _known = [];

    public IReadOnlyList<AppDefinition> All { get; private set; } = [];

    /// <returns>Whether something is different.</returns>
    public bool Update(IReadOnlyList<InstalledPackage> packages)
    {
        // An application that has stayed the same stays the same object, so that the dock does not have to change.
        _known = packages.Where(static package => package.Manifest.Kind == PackageKind.App).ToDictionary(
            static package => package.Name,
            package => _known.TryGetValue(package.Name, out var known) && AreSame(known.Manifest, package.Manifest) ? known : (package.Manifest, Create(package.Manifest)));
        AppDefinition[] now = [.. _known.Values.Select(static known => known.App)];
        if (All.SequenceEqual(now))
        {
            return false;
        }

        All = now;
        return true;
    }

    public AppDefinition? Find(string id) => All.FirstOrDefault(app => app.Id == id);

    private static bool AreSame(PackageManifest first, PackageManifest second) =>
        first.Version == second.Version && first.Title == second.Title && first.Description == second.Description && first.Icon == second.Icon && first.Width == second.Width && first.Height == second.Height
        && first.Titles.OrderBy(static pair => pair.Key).SequenceEqual(second.Titles.OrderBy(static pair => pair.Key));

    private static AppDefinition Create(PackageManifest manifest) => new(
        Prefix + manifest.Name,
        Avalonia.Application.Current?.TryGetResource($"Icon.{manifest.Icon}", null, out _) == true ? manifest.Icon : UsualIcon,
        texts => manifest.GetTitle(GetLanguage(texts)),
        _ => manifest.Description,
        desktop => new PackageAppViewModel(desktop, manifest.Name),
        manifest.Width,
        manifest.Height,
        IsPinned: false);

    public static string GetLanguage(TextSet texts) => texts == TextSet.For(InterfaceLanguage.Russian) ? "ru" : texts == TextSet.For(InterfaceLanguage.Italian) ? "it" : "en";
}
