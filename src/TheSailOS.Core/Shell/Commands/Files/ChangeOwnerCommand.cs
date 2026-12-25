namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class ChangeOwnerCommand(SailSystem system) : IShellCommand
{
    public string Name => "chown";

    public string Summary => "Changes the owner and the group";

    public string Usage => "chown <owner>[:group] <path...>, or chown :<group> <path...>";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count < 2)
        {
            return ExitCode.InvalidUsage;
        }

        string[] names = context.Arguments[0].Split(':');
        string? owner = names[0].Length > 0 ? names[0] : null;
        string? group = names.Length > 1 && names[1].Length > 0 ? names[1] : null;
        if (names.Length > 2 || (owner is null && group is null))
        {
            return ExitCode.InvalidUsage;
        }

        foreach (string path in context.Arguments.Skip(1))
        {
            OwnershipChange.Apply(system, context.Session, path, owner: owner, group: group);
        }

        return ExitCode.Success;
    }
}
