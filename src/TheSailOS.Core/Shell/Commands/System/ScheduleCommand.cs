using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Scheduling;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class ScheduleCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "schedule";

    public string Summary => "Runs commands by themselves at certain times, with your rights";

    public string Usage =>
        "schedule [list], or schedule add '<every 10m | daily 07:30 | at 2026-12-31 23:59 | startup>' '<command>', or schedule run|remove <number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ShellSession session = context.Session;
        switch (context.Arguments)
        {
            case [] or ["list"]:
                foreach (ScheduledTask task in runtime.Tasks.GetVisible(session.Identity))
                {
                    string last = task.LastRun is { } run ? $"{Time(run)} -> {task.LastExitCode}" : "never";
                    context.Output.WriteLine($"{task.Id,3}  {task.Owner}  {task.Schedule.Text}  {task.Command}");
                    context.Output.WriteLine($"     next: {(task.NextRun is { } next ? Time(next) : "at the next start")}, last: {last}{(task.IsRunning ? ", running" : "")}");
                }

                return ExitCode.Success;

            case ["add", var schedule, var command]:
                ScheduledTask added = runtime.Tasks.Add(session.Account, TaskSchedule.Parse(schedule), command);
                context.Output.WriteLine($"Task {added.Id} added: {added.Schedule.Text}");
                Log(session, $"Task {added.Id} added");
                return ExitCode.Success;

            case ["run", var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id):
                runtime.StartTask(runtime.Tasks.Get(id, session.Identity));
                return ExitCode.Success;

            case ["remove", var number] when int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id):
                runtime.Tasks.Remove(runtime.Tasks.Get(id, session.Identity));
                Log(session, $"Task {id} removed");
                return ExitCode.Success;

            default:
                return ExitCode.InvalidUsage;
        }
    }

    private string Time(DateTimeOffset time) => TimeZoneInfo.ConvertTime(time, runtime.Clock.LocalTimeZone).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Without the command: it may contain a password.</summary>
    private void Log(ShellSession session, string message) => runtime.System.Log.Write(EventLevel.Info, session.UserName, message);
}
