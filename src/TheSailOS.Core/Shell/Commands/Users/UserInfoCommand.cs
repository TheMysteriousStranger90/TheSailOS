using System.Globalization;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class UserInfoCommand(UserDirectory users) : IShellCommand
{
    public string Name => "userinfo";

    public string Summary => "Shows an account; administrators can look at all of them";

    public string Usage => "userinfo [name]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        string name = context.Arguments.ElementAtOrDefault(0) ?? context.Session.UserName;
        if (!context.Session.Identity.IsAdministrator && !context.Session.Identity.Is(name))
        {
            context.Error.WriteLine($"{Name}: you can only look at your own account");
            return ExitCode.Denied;
        }

        UserAccount account = users.Get(name);
        context.Output.WriteLine($"Name:             {account.Name}");
        context.Output.WriteLine($"Groups:           {string.Join(", ", account.Groups)}");
        context.Output.WriteLine($"Home:             {account.HomeDirectory}");
        context.Output.WriteLine($"Password changed: {account.PasswordChanged.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}");
        return ExitCode.Success;
    }
}
