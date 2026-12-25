using TheSailOS.Core.Logging;
using TheSailOS.Core.Scheduling;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class DeleteUserCommand(SailSystem system, TaskTable tasks) : IShellCommand
{
    public string Name => "deleteuser";

    public string Summary => "Deletes an account and its home directory";

    public string Usage => "deleteuser <name>";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        UserAccount account = system.Users.Get(name);
        if (account.Name == context.Session.UserName)
        {
            context.Error.WriteLine($"{Name}: you cannot delete yourself");
            return ExitCode.Failure;
        }

        if (!context.Terminal.Confirm($"Delete {account.Name} with {account.HomeDirectory} and all files in it?"))
        {
            context.Output.WriteLine("Nothing was deleted.");
            return ExitCode.Failure;
        }

        system.Users.Delete(account.Name, heir: context.Session.UserName);
        tasks.RemoveOwner(account.Name);
        system.Log.Write(EventLevel.Info, context.Session.UserName, $"User {account.Name} deleted");
        return ExitCode.Success;
    }
}
