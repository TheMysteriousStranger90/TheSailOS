using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Time;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class SetTimeCommand(SailSystem system) : IShellCommand
{
    public string Name => "settime";

    public string Summary => "Sets the clock; the time zone is the setting time.zone-minutes";

    public string Usage => "settime <2026-12-31> <23:59>";

    public bool RequiresAdministrator => true;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var date, var time] || !TimeInput.TryParse($"{date} {time}", out DateTime local))
        {
            return ExitCode.InvalidUsage;
        }

        system.Clock.Set(local);
        system.Log.Write(EventLevel.Info, context.Session.UserName, "The clock was set");
        context.Output.WriteLine(system.Clock.GetLocalNow().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
        return ExitCode.Success;
    }
}
