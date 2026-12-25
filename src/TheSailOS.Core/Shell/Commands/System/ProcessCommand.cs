using System.Globalization;
using TheSailOS.Core.Processes;

namespace TheSailOS.Core.Shell.Commands.System;

public sealed class ProcessCommand(ProcessTable processes, TimeProvider clock) : IShellCommand
{
    public string Name => "process";

    public IReadOnlyList<string> OtherNames => ["ps"];

    public string Summary => "Shows what is running and stops it";

    public string Usage => "process [list], or process info|stop <number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case [] or ["list"]:
                context.Output.WriteLine($"{"No",4}  {"Name",-16} {"Kind",-8} {"Owner",-12} {"Processor",10}");
                foreach (SailProcess process in processes.Processes)
                {
                    context.Output.WriteLine(
                        $"{process.Id,4}  {process.Name,-16} {process.Kind,-8} {process.Owner,-12} {Seconds(process.ProcessorTime),10}");
                }

                return ExitCode.Success;

            case ["info", var number] when TryFind(number, out SailProcess? process):
                context.Output.WriteLine($"Name:           {process.Name}");
                context.Output.WriteLine($"Kind:           {process.Kind}");
                context.Output.WriteLine($"Owner:          {process.Owner}");
                context.Output.WriteLine($"Running for:    {Scheduling.TimeText.Format(clock.GetUtcNow() - process.Started)}");
                context.Output.WriteLine($"Processor time: {Seconds(process.ProcessorTime)}");
                return ExitCode.Success;

            case ["stop", var number] when TryFind(number, out SailProcess? process):
                return Stop(process, context);

            case ["info" or "stop", _]:
                context.Error.WriteLine($"{Name}: there is no such process");
                return ExitCode.Failure;

            default:
                return ExitCode.InvalidUsage;
        }
    }

    private int Stop(SailProcess process, CommandContext context)
    {
        if (process.Kind == ProcessKind.Service)
        {
            context.Error.WriteLine($"{Name}: use 'service stop {process.Name}'");
            return ExitCode.Failure;
        }

        if (!context.Session.Identity.IsAdministrator && !context.Session.Identity.Is(process.Owner))
        {
            context.Error.WriteLine($"{Name}: this process belongs to {process.Owner}");
            return ExitCode.Denied;
        }

        process.Cancel();
        return ExitCode.Success;
    }

    private bool TryFind(string number, [global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out SailProcess? process)
    {
        process = int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
            ? processes.Processes.FirstOrDefault(candidate => candidate.Id == id)
            : null;
        return process is not null;
    }

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s";
}
