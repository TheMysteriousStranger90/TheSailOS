using System.Globalization;

namespace TheSailOS.Core.Shell.Commands.Text;

public sealed class SequenceCommand : IShellCommand
{
    public string Name => "seq";

    public string Summary => "Prints whole numbers, one per line";

    public string Usage => "seq [first] <last>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int first = 1;
        if (context.Arguments.Count is < 1 or > 2
            || !TryParse(context.Arguments[^1], out int last)
            || (context.Arguments.Count == 2 && !TryParse(context.Arguments[0], out first)))
        {
            return ExitCode.InvalidUsage;
        }

        for (long number = first; number <= last; number++)
        {
            context.Terminal.ThrowIfInterrupted();
            context.Output.WriteLine(number);
        }

        return ExitCode.Success;
    }

    private static bool TryParse(string text, out int number) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
}
