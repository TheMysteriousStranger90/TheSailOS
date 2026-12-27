using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

/// <summary>Changes permissions, owner or group for the commands that do so, and puts it into the event log.</summary>
internal static class OwnershipChange
{
    public static void Apply(
        SailSystem system, ShellSession session, string path, PermissionSet? permissions = null, string? owner = null, string? group = null)
    {
        // Take the names from the accounts: a file must not belong to somebody who does not exist.
        string? realOwner = owner is null ? null : system.Users.Get(owner).Name;
        if (group is not null && !system.Users.Accounts.Any(account => account.Identity.IsInGroup(group)))
        {
            throw new ArgumentException($"nobody is in the group '{group}'");
        }

        FileEntry entry = system.Files.SetOwnership(session.Identity, session.Resolve(path), permissions, realOwner, group);
        system.Log.Write(
            EventLevel.Info, session.UserName, $"Permissions of {entry.Path}: {entry.Ownership.Permissions} {entry.Ownership.Owner} {entry.Ownership.Group}");
    }
}
