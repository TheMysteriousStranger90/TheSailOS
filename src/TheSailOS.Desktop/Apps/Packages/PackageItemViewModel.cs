using TheSailOS.Core.Packages;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>A line in the list of packages.</summary>
public sealed record PackageItemViewModel(InstalledPackage Package, string Title)
{
    public string Id => "Package-" + Package.Name;

    public string Version => Package.Manifest.Version.ToString();

    public string Icon => Package.Manifest.Kind == PackageKind.App ? "Package" : "Console";
}
