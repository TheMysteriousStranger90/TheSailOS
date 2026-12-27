using System.Net;
using TheSailOS.Core.Lua;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Packages;

/// <summary>
/// Lets a package do only what its user has allowed. Its own files are always there, in <c>sail.data</c>. Paths without a
/// beginning are there too for an application, and for a command where its user is. Whatever it was allowed, it never reaches the hidden files of the user (passwords of web sites, its own permissions) and those of the system.
/// </summary>
public sealed class PackageAccess(ShellSession session, InstalledPackage package) : LuaAccess(session, package.Directory)
{
    private static readonly SailPath s_system = SailPath.Root.Combine("System");

    public override SailPath? OwnFiles => package.DataDirectory;

    public override SailPath Resolve(string path, bool isWriting)
    {
        ArgumentNullException.ThrowIfNull(path);

        SailPath home = Session.Account.HomeDirectory;
        SailPath resolved = path == "~" ? home
            : path.StartsWith("~/", StringComparison.Ordinal) ? SailPath.Parse(path[2..], home)
            : SailPath.Parse(path, package.Manifest.Kind == PackageKind.App ? package.DataDirectory : Session.CurrentDirectory);
        if (resolved.IsWithin(package.DataDirectory) || (!isWriting && resolved.IsWithin(package.Directory)))
        {
            return resolved;
        }

        bool isHidden = resolved.IsWithin(s_system) || (resolved.IsWithin(home) && resolved.Segments.Skip(home.Segments.Count).Any(static name => name.StartsWith('.')));
        bool isAllowed = !isHidden && package.Granted.Any(permission =>
            (permission.Kind == PermissionKind.Write || (permission.Kind == PermissionKind.Read && !isWriting))
            && resolved.IsWithin(permission.Target == "~" ? home : permission.Target.StartsWith("~/", StringComparison.Ordinal) ? SailPath.Parse(permission.Target[2..], home) : SailPath.Parse(permission.Target)));
        return isAllowed ? resolved : throw Refuse($"{(isWriting ? "write" : "read")} {resolved}");
    }

    public override bool RequireNetwork(string server)
    {
        ArgumentNullException.ThrowIfNull(server);

        PackageRight? permission = package.Granted.FirstOrDefault(permission => permission.Kind == PermissionKind.Network && Fits(server, permission.Target));
        return permission is null ? throw Refuse($"network {server}")

            // A name of the internet that leads into the house is a trick. A machine in the house has to be named itself.
            : permission.Target == server && (IPAddress.TryParse(server, out _) || !server.Contains('.', StringComparison.Ordinal));
    }

    public override string GetCommandLine(IReadOnlyList<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        string name = words[0];
        return package.Granted.Any(permission => permission.Kind == PermissionKind.Run && permission.Target.Equals(name, StringComparison.OrdinalIgnoreCase))
            ? Quote(words)
            : throw Refuse($"run {name}");
    }

    public override void RequireNotifications() => Require(PermissionKind.Notify);

    public override void RequireSound() => Require(PermissionKind.Sound);

    private static bool Fits(string server, string target) =>
        target == "*" || server.Equals(target, StringComparison.OrdinalIgnoreCase) || (target.StartsWith("*.", StringComparison.Ordinal) && server.EndsWith(target[1..], StringComparison.OrdinalIgnoreCase));

    private void Require(PermissionKind kind)
    {
        if (!package.Granted.Any(permission => permission.Kind == kind))
        {
            throw Refuse(new PackageRight(kind, "").ToString());
        }
    }

    private UnauthorizedAccessException Refuse(string what) => new($"{package.Name} is not allowed to do this: {what}");
}
