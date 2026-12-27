using TheSailOS.Core.History;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

public sealed class SnapshotCommand(SailSystem system) : IShellCommand
{
    public string Name => "snapshot";

    public string Summary => "Marks this moment, so that you find it again";

    public string Usage => "snapshot [name], or snapshot -l to list";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        switch (context.Arguments)
        {
            case ["-l"]:
                foreach (HistoryStep step in system.TimeMachine.GetSteps(context.Session.Identity).Where(step => step.IsSnapshot))
                {
                    context.Output.WriteLine($"{step.Id,5}  {StepText.FormatTime(step.Time, system.Clock)}  {step.User,-10}  {step.Changes[0].Subject}".TrimEnd());
                }

                return ExitCode.Success;

            case [['-', ..], ..]:
                return ExitCode.InvalidUsage;

            default:
                HistoryStep made = system.TimeMachine.Snapshot(context.Session.Identity, string.Join(' ', context.Arguments));
                context.Output.WriteLine($"Snapshot {made.Id}. restore -b {made.Id} <path> goes back to it.");
                return ExitCode.Success;
        }
    }
}
