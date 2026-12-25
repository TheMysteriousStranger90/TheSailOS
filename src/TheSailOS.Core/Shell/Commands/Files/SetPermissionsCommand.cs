using TheSailOS.Core.Security;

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

        OwnershipChange.Apply(
            system, context.Session, arguments[0], permissions, arguments.ElementAtOrDefault(2), arguments.ElementAtOrDefault(3));
        return ExitCode.Success;
    }
}
