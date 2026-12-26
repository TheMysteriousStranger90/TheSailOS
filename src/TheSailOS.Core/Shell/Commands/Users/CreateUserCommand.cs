using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class CreateUserCommand(AccountManager accounts) : IShellCommand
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
        accounts.Create(context.Session.UserName, name, password);
        return ExitCode.Success;
    }
}
