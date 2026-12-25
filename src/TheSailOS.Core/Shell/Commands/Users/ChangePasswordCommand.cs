using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class ChangePasswordCommand(SailSystem system) : IShellCommand
{
    public string Name => "changepassword";

    public IReadOnlyList<string> OtherNames => ["passwd"];

    public string Summary => "Changes your password";

    public string Usage => "changepassword";

    public bool AsksForPassword => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // No arguments on purpose: what is typed on the command line is visible.
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        LoginResult result = system.Authenticator.Login(
            context.Session.UserName, context.Terminal.Prompt.ReadSecret("Current password: "));
        if (result.Account is not { } account)
        {
            context.Error.WriteLine(result.Status == LoginStatus.Locked
                ? "Too many wrong passwords. Try again later."
                : "This is not your current password.");
            return ExitCode.Denied;
        }

        return new LoginFlow(system, context.Terminal).ReadNewPassword(account) ? ExitCode.Success : ExitCode.Failure;
    }
}
