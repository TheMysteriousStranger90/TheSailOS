using TheSailOS.Core.Logging;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class LogoutCommand(EventLog log) : IShellCommand
{
    public string Name => "logout";

    public IReadOnlyList<string> OtherNames => ["login"];

    public string Summary => "Ends your session and shows the login";

    public string Usage => "logout";

    public bool AsksForPassword => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        log.Write(EventLevel.Info, context.Session.UserName, "Session ended");
        context.Session.End();
        return ExitCode.Success;
    }
}
