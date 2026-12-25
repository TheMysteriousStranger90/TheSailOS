using TheSailOS.Core.Logging;

namespace TheSailOS.Core.Shell.Commands.Users;

public sealed class LogoutCommand(EventLog log) : IShellCommand
{
    public string Name => "logout";

    public string Summary => "Ends your session";

    public string Usage => "logout";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        log.Write(EventLevel.Info, context.Session.UserName, "Session ended");
        context.Session.End();
        return ExitCode.Success;
    }
}
