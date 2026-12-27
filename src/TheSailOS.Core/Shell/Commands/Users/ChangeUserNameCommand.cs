using TheSailOS.Core.Logging;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class ChangeUserNameCommand(SailSystem system, TaskTable tasks) : IShellCommand
{
    public string Name => "changeusername";

    public string Summary => "Changes your user name and moves your home directory";

    public string Usage => "changeusername <new name>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var newName])
        {
            return ExitCode.InvalidUsage;
        }

        string oldName = context.Session.UserName;
        system.Users.Rename(oldName, newName);
        context.Session.Follow(newName);
        tasks.ReplaceOwner(oldName, newName);
        system.Log.Write(EventLevel.Info, newName, $"Renamed from {oldName}");
        return ExitCode.Success;
    }
}
