using System.Globalization;
using TheSailOS.Core.History;

namespace TheSailOS.Core.Shell.Commands.TimeTravel;

public sealed class UndoCommand(SailSystem system) : IShellCommand
{
    private const int DefaultCount = 20;

    public string Name => "undo";

    public string Summary => "Takes back your last change of files or settings";

    public string Usage => "undo, undo <step>, or undo -l [-n count] to list the steps";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "l", "n", out CommandOptions? options)
            || !options.TryGetCount('n', DefaultCount, out int count) || options.Operands.Count > 1)
        {
            return ExitCode.InvalidUsage;
        }

        TimeMachine machine = system.TimeMachine;
        if (options.Has('l'))
        {
            foreach (HistoryStep step in machine.GetSteps(context.Session.Identity).TakeLast(count))
            {
                context.Terminal.ThrowIfInterrupted();
                string note = step.IsUndone ? "  (taken back)" : "";
                context.Output.WriteLine($"{step.Id,5}  {StepText.FormatTime(step.Time, system.Clock)}  {step.User,-10}  {StepText.Describe(step)}{note}");
            }

            return ExitCode.Success;
        }

        HistoryStep? undone;
        if (options.Operands is [var text])
        {
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
            {
                return ExitCode.InvalidUsage;
            }

            undone = machine.TakeBack(context.Session.Identity, id);
        }
        else
        {
            undone = machine.Undo(context.Session.Identity);
        }

        if (undone is null)
        {
            context.Error.WriteLine($"{Name}: there is nothing to take back");
            return ExitCode.Failure;
        }

        context.Output.WriteLine($"Taken back: {StepText.Describe(undone)}");
        return ExitCode.Success;
    }
}
