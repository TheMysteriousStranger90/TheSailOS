using TheSailOS.Core.Planning;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Packages;

/// <summary>What each user has allowed their packages, in <c>~/.packages.list</c>. No package can reach the file.</summary>
public sealed class PackageGrantList(FileService files) : UserList<PackageGrant>(files, ".packages.list")
{
    protected override IEnumerable<string> Format(PackageGrant item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return [item.Name, .. item.Permissions.Select(static permission => permission.ToString())];
    }

    protected override PackageGrant? Parse(string[] fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields.Length > 0 && PackageManifest.IsValidName(fields[0])
            ? new PackageGrant(fields[0], [.. fields.Skip(1).Select(static text => PackageRight.TryParse(text, out PackageRight? permission) ? permission : null).OfType<PackageRight>()])
            : null;
    }
}
