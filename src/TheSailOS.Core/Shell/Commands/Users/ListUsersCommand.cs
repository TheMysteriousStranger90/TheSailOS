using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class ListUsersCommand(UserDirectory users, TimeProvider clock) : IShellCommand
{
    public string Name => "listusers";

    public string Summary => "Lists the accounts";

    public string Usage => "listusers";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        foreach (UserAccount account in users.Accounts)
        {
            string state = account.IsDisabled ? "disabled"
                : account.LockedUntil > clock.GetUtcNow() ? "locked"
                : account.MustChangePassword ? "new password required"
                : "active";
            context.Output.WriteLine($"{account.Name,-20}  {state,-21}  {string.Join(", ", account.Groups)}");
        }

        return ExitCode.Success;
    }
}
