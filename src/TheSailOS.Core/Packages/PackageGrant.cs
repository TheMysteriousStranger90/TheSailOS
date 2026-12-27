namespace TheSailOS.Core.Packages;

/// <summary>What a user has allowed a package.</summary>
public sealed record PackageGrant(string Name, IReadOnlyList<PackageRight> Permissions);
