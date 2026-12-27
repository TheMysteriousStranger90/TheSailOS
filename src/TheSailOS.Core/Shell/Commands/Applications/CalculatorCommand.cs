using TheSailOS.Core.Applications;

namespace TheSailOS.Core.Shell.Commands.Applications;

public sealed class CalculatorCommand : IShellCommand
{
    public string Name => "calculator";

    public IReadOnlyList<string> OtherNames => ["calc"];

    public string Summary => "Calculates, for example: calc '2 * (3 + 4) ^ 2'";

    public string Usage => "calculator ['expression']; knows + - * / % ^ ( ) pi e sqrt abs round sin cos tan ln log";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments.Count > 0)
        {
            context.Output.WriteLine(Calculator.Format(Calculator.Evaluate(string.Join(' ', context.Arguments))));
            return ExitCode.Success;
        }

        context.Output.WriteLine("Type an expression, or an empty line to leave.");
        while (context.Terminal.Prompt.ReadLine("= ") is { Length: > 0 } expression && expression != "exit")
        {
            try
            {
                context.Output.WriteLine(Calculator.Format(Calculator.Evaluate(expression)));
            }
            catch (FormatException exception)
            {
                context.Error.WriteLine(exception.Message);
            }
        }

        return ExitCode.Success;
    }
}
