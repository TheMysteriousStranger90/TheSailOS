using TheSailOS.Core.Logging;
using TheSailOS.Core.Security;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class UserAdminCommand(SailSystem system) : IShellCommand
{
    public string Name => "useradmin";

    public string Summary => "Changes the rights and the state of an account";

    public string Usage => "useradmin grant|revoke|enable|disable|unlock|reset <name>, or useradmin join|leave <name> <group>";

    public bool RequiresAdministrator => true;

    public bool AsksForPassword => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        UserDirectory users = system.Users;
        switch (context.Arguments)
        {
            case ["grant", var name]:
                users.AddToGroup(name, Identity.AdministratorsGroup);
                break;
            case ["revoke", var name]:
                users.RemoveFromGroup(name, Identity.AdministratorsGroup);
                break;
            case ["join", var name, var group]:
                users.AddToGroup(name, group);
                break;
            case ["leave", var name, var group]:
                users.RemoveFromGroup(name, group);
                break;
            case ["enable" or "unlock", var name]:
                users.SetDisabled(name, isDisabled: false);
                break;
            case ["disable", var name]:
                users.SetDisabled(name, isDisabled: true);
                break;
            case ["reset", var name]:
                UserAccount account = users.Get(name);
                users.SetPassword(account.Name, context.Terminal.Prompt.ReadSecret($"New password for {account.Name}: "), mustChange: true);
                break;
            default:
                return ExitCode.InvalidUsage;
        }

        system.Log.Write(EventLevel.Info, context.Session.UserName, $"useradmin {string.Join(' ', context.Arguments)}");
        return ExitCode.Success;
    }
}
