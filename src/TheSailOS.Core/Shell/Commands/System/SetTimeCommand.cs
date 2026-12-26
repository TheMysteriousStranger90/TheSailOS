using System.Globalization;
using System.Net.Sockets;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Shell.Commands.Network;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class SetTimeCommand(SailSystem system, TimeService service) : IShellCommand
{
    public string Name => "settime";

    public string Summary => "Sets the clock; the time zone is the setting time.zone-minutes";

    public string Usage => "settime <2026-12-31> <23:59>, or settime -s <time server>[:port]";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is ["-s", var server])
        {
            return Synchronize(server, context);
        }

        if (context.Arguments is not [var date, var time] || !TimeInput.TryParse($"{date} {time}", out DateTime local))
        {
            return ExitCode.InvalidUsage;
        }

        system.Clock.Set(local);
        system.Log.Write(EventLevel.Info, context.Session.UserName, "The clock was set");
        WriteTime(context);
        return ExitCode.Success;
    }

    private int Synchronize(string server, CommandContext context)
    {
        string[] parts = server.Split(':');
        int port = TimeServer.DefaultPort;
        if (parts.Length > 2 || (parts.Length == 2 && !HostName.TryParsePort(parts[1], out port)))
        {
            return ExitCode.InvalidUsage;
        }

        TimeSpan? difference;
        try
        {
            difference = service.Synchronize(parts[0], port, context.Terminal.IsInterrupted);
        }
        catch (SocketException)
        {
            difference = null;
        }

        context.Terminal.ThrowIfInterrupted();
        if (difference is null)
        {
            context.Error.WriteLine($"{parts[0]} did not tell the time");
            return ExitCode.Failure;
        }

        WriteTime(context);
        return ExitCode.Success;
    }

    private void WriteTime(CommandContext context) =>
        context.Output.WriteLine(system.Clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
}
