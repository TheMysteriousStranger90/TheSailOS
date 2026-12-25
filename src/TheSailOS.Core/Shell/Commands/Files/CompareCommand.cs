using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell.Commands.Files;

public sealed class CompareCommand(FileService files) : IShellCommand
{
    public string Name => "compare";

    public IReadOnlyList<string> OtherNames => ["cmp"];

    public string Summary => "Checks whether two files are the same, byte by byte";

    public string Usage => "compare <file> <file>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Arguments is not [var left, var right])
        {
            return ExitCode.InvalidUsage;
        }

        ShellSession session = context.Session;
        byte[] first = files.ReadAllBytes(session.Identity, session.Resolve(left));
        byte[] second = files.ReadAllBytes(session.Identity, session.Resolve(right));
        int common = first.AsSpan().CommonPrefixLength(second);
        if (common == first.Length && common == second.Length)
        {
            return ExitCode.Success;
        }

        context.Output.WriteLine($"{left} and {right} differ at byte {common + 1}");
        return ExitCode.Failure;
    }
}
