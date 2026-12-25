using System.Globalization;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class TimerCommand(TimerTable timers, TimeProvider clock) : IShellCommand
{
    public string Name => "timer";

    public string Summary => "Reminds you of something with a message and a tone";

    public string Usage => "timer <time such as 5m or 1h30m> [text...], or timer [list], or timer stop <number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string owner = context.Session.UserName;
        switch (context.Arguments)
        {
            case [] or ["list"]:
                foreach (UserTimer timer in timers.GetTimers(owner))
                {
                    context.Output.WriteLine($"{timer.Id,3}  in {TimeText.Format(timer.Due - clock.GetUtcNow()),-10} {timer.Text}");
                }

                return ExitCode.Success;

            case ["stop", var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id):
                timers.Remove(id, owner);
                return ExitCode.Success;

            case [var time, ..] when TimeText.TryParseDuration(time, out TimeSpan duration):
                string text = context.Arguments.Count > 1 ? string.Join(' ', context.Arguments.Skip(1)) : "time is up";
                UserTimer added = timers.Add(owner, duration, text);
                context.Output.WriteLine($"Timer {added.Id} set for {TimeText.Format(duration)}");
                return ExitCode.Success;

            default:
                return ExitCode.InvalidUsage;
        }
    }
}
