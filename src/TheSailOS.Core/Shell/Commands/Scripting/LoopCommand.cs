using TheSailOS.Core.Shell.Execution;

namespace TheSailOS.Core.Shell.Commands.Scripting;

/// <summary><c>break</c> and <c>continue</c>.</summary>
public sealed class LoopCommand : IShellCommand
{
    private readonly ShellFlow _flow;

    private LoopCommand(string name, string summary, ShellFlow flow)
    {
        Name = name;
        Summary = summary;
        _flow = flow;
    }

    public static LoopCommand Break { get; } = new("break", "Leaves the loop around it", ShellFlow.Break);

    public static LoopCommand Continue { get; } = new("continue", "Goes on with the next round of the loop", ShellFlow.Continue);

    public string Name { get; }

    public string Summary { get; }

    public string Usage => Name;

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Frame.LoopDepth == 0)
        {
            context.Error.WriteLine($"{Name}: there is no loop around it");
            return ExitCode.Failure;
        }

        context.Frame.Flow = _flow;
        return ExitCode.Success;
    }
}
