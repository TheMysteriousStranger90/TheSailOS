using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Packages;

/// <summary>A package of a user.</summary>
/// <param name="Manifest">What it says about itself.</param>
/// <param name="Directory">Where its files are.</param>
/// <param name="Granted">What the user has allowed. It may be less than the package has asked for.</param>
public sealed record InstalledPackage(PackageManifest Manifest, SailPath Directory, IReadOnlyList<PackageRight> Granted)
{
    public string Name => Manifest.Name;

    /// <summary>What it has written itself.</summary>
    public SailPath DataDirectory => Directory.Parent.Combine(".data").Combine(Name);
}
