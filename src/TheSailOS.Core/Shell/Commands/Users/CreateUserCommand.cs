using TheSailOS.Core.Logging;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class CreateUserCommand(SailSystem system) : IShellCommand
{
    public string Name => "createuser";

    public string Summary => "Creates an account; asks for a first password";

    public string Usage => "createuser <name>";

    public bool RequiresAdministrator => true;

    public bool AsksForPassword => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var name])
        {
            return ExitCode.InvalidUsage;
        }

        UserNames.Validate(name);
        string password = context.Terminal.Prompt.ReadSecret($"First password for {name}: ");

        // The administrator knows this password, so the user has to replace it.
        system.Users.Create(name, password, isAdministrator: false, mustChangePassword: true);
        system.Log.Write(EventLevel.Info, context.Session.UserName, $"User {name} created");
        return ExitCode.Success;
    }
}
