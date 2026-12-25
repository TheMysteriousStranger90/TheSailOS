using TheSailOS.Core.Security;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ChangeModeCommand(SailSystem system) : IShellCommand
{
    public string Name => "chmod";

    public string Summary => "Changes permissions, written in the order of Unix";

    public string Usage => "chmod <permissions such as 640, +x or -x> <path...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count < 2)
        {
            return ExitCode.InvalidUsage;
        }

        string mode = context.Arguments[0];
        ShellSession session = context.Session;
        foreach (string path in context.Arguments.Skip(1))
        {
            PermissionSet permissions;
            if (mode is "+x" or "-x")
            {
                PermissionSet current = system.Files.GetEntry(session.Identity, session.Resolve(path)).Ownership.Permissions;
                permissions = mode == "-x" ? current.WithoutEnter() : current.WithEnter();
            }
            else if (!PermissionSet.TryParse(mode, out permissions))
            {
                return ExitCode.InvalidUsage;
            }

            OwnershipChange.Apply(system, session, path, permissions);
        }

        return ExitCode.Success;
    }
}
