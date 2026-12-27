using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class UserAdminCommand(SailSystem system, AccountManager accounts) : IShellCommand
{
    public string Name => "useradmin";

    public string Summary => "Changes the rights and the state of an account";

    public string Usage => "useradmin grant|revoke|enable|disable|unlock|reset <name>, or useradmin join|leave <name> <group>";

    public bool RequiresAdministrator => true;

    public bool AsksForPassword => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string administrator = context.Session.UserName;
        switch (context.Arguments)
        {
            case ["grant", var name]:
                accounts.SetAdministrator(administrator, name, isAdministrator: true);
                break;
            case ["revoke", var name]:
                accounts.SetAdministrator(administrator, name, isAdministrator: false);
                break;
            case ["join", var name, var group]:
                accounts.SetMembership(administrator, name, group, isMember: true);
                break;
            case ["leave", var name, var group]:
                accounts.SetMembership(administrator, name, group, isMember: false);
                break;
            case ["enable" or "unlock", var name]:
                accounts.SetDisabled(administrator, name, isDisabled: false);
                break;
            case ["disable", var name]:
                accounts.SetDisabled(administrator, name, isDisabled: true);
                break;
            case ["reset", var name]:
                UserAccount account = system.Users.Get(name);
                accounts.ResetPassword(administrator, account.Name, context.Terminal.Prompt.ReadSecret($"New password for {account.Name}: "));
                break;
            default:
                return ExitCode.InvalidUsage;
        }

        return ExitCode.Success;
    }
}
