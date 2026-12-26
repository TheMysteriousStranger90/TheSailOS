using TheSailOS.Core.History;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

public sealed class RedoCommand(TimeMachine machine) : IShellCommand
{
    public string Name => "redo";

    public string Summary => "Does again what undo has just taken back";

    public string Usage => "redo";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 0)
        {
            return ExitCode.InvalidUsage;
        }

        if (machine.Redo(context.Session.Identity) is not { } step)
        {
            context.Error.WriteLine($"{Name}: there is nothing to do again");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"Done again: {StepText.Describe(step)}");
        return ExitCode.Success;
    }
}
