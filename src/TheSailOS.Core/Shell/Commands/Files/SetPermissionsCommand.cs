using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class SetPermissionsCommand(SailSystem system) : IShellCommand
{
    public string Name => "setpermissions";

    public string Summary => "Changes permissions; administrators can also change owner and group";

    public string Usage => "setpermissions <path> <permissions such as 640 or rw-r-----> [owner] [group]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IReadOnlyList<string> arguments = context.Arguments;
        if (arguments.Count is < 2 or > 4 || !PermissionSet.TryParse(arguments[1], out PermissionSet permissions))
        {
            return ExitCode.InvalidUsage;
        }

        // Take the names from the directory: a file must not belong to somebody who does not exist.
        string? owner = arguments.Count > 2 ? system.Users.Get(arguments[2]).Name : null;
        string? group = arguments.Count > 3 ? arguments[3] : null;
        if (group is not null && !system.Users.Accounts.Any(account => account.Identity.IsInGroup(group)))
        {
            context.Error.WriteLine($"{Name}: nobody is in the group '{group}'");
            return ExitCode.Failure;
        }

        FileEntry entry = system.Files.SetOwnership(
            context.Session.Identity, context.Session.Resolve(arguments[0]), permissions, owner, group);
        system.Log.Write(
            EventLevel.Info, context.Session.UserName, $"Permissions of {entry.Path}: {entry.Ownership.Permissions} {entry.Ownership.Owner} {entry.Ownership.Group}");
        return ExitCode.Success;
    }
}
