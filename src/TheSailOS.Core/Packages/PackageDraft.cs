namespace TheSailOS.Core.Packages;

/// <summary>A package that was read but not installed yet. The user sees what it wants before anything is written.</summary>
/// <param name="Manifest">What it says about itself.</param>
/// <param name="Files">Its files, by their paths in the package.</param>
public sealed record PackageDraft(PackageManifest Manifest, IReadOnlyDictionary<string, byte[]> Files)
{
    public long Size => Files.Values.Sum(static contents => (long)contents.Length);
}
