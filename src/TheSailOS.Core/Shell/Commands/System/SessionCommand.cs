using System.Globalization;
using TheSailOS.Core.Logging;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class SessionCommand(SessionTable sessions, EventLog log, TimeProvider clock) : IShellCommand
{
    public string Name => "session";

    public string Summary => "Shows who is logged in on which console and ends sessions";

    public string Usage => "session [list], or session kill <number>; Alt+F1, Alt+F2 and so on change the console";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case [] or ["list"]:
                context.Output.WriteLine($"{"No",4}  {"User",-20} {"Console",7} {"Since",10} {"Idle",8} {"Commands",9}");
                foreach (SessionEntry entry in sessions.Entries)
                {
                    DateTimeOffset now = clock.GetUtcNow();
                    context.Output.WriteLine(
                        $"{entry.Id,4}  {entry.Session.UserName,-20} {entry.Console,7} {Scheduling.TimeText.Format(now - entry.Started),10} {Scheduling.TimeText.Format(now - entry.LastActivity),8} {entry.CommandCount,9}");
                }

                return ExitCode.Success;

            case ["kill", var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id):
                return Kill(id, context);

            default:
                return ExitCode.InvalidUsage;
        }
    }

    private int Kill(int id, CommandContext context)
    {
        if (sessions.Entries.FirstOrDefault(entry => entry.Id == id) is not { } target)
        {
            context.Error.WriteLine($"{Name}: there is no session {id}");
            return ExitCode.Failure;
        }

        if (!context.Session.Identity.IsAdministrator && !context.Session.Identity.Is(target.Session.UserName))
        {
            context.Error.WriteLine($"{Name}: this session belongs to {target.Session.UserName}");
            return ExitCode.Denied;
        }

        log.Write(EventLevel.Info, context.Session.UserName, $"Session of {target.Session.UserName} on console {target.Console} ended");
        target.Session.End();
        return ExitCode.Success;
    }
}
