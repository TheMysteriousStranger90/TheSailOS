namespace TheSailOS.Core.Shell;

/// <summary>Runs one command line and turns every failure into a message and an exit code.</summary>
public sealed class CommandInterpreter(CommandRegistry registry)
{
    public int Execute(string line, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        if (!CommandLineTokenizer.TryTokenize(line, out IReadOnlyList<string> tokens, out string? syntaxError))
        {
            error.WriteLine(syntaxError);
            return ExitCode.InvalidUsage;
        }

        if (tokens.Count == 0)
        {
            return ExitCode.Success;
        }

        string name = tokens[0];
        if (!registry.TryGet(name, out IShellCommand? command))
        {
            string? similar = registry.FindSimilar(name);
            error.WriteLine(similar is null
                ? $"Unknown command: {name}. Type 'help' for the list."
                : $"Unknown command: {name}. Did you mean '{similar}'?");
            return ExitCode.CommandNotFound;
        }

        var context = new CommandContext([.. tokens.Skip(1)], output, error);
        int exitCode = Run(command, context);

        if (exitCode == ExitCode.InvalidUsage)
        {
            error.WriteLine($"Usage: {command.Usage}");
        }

        return exitCode;
    }

    private static int Run(IShellCommand command, CommandContext context)
    {
        try
        {
            return command.Execute(context);
        }
#pragma warning disable CA1031 // The outermost boundary: a failing command must not take the kernel down.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            context.Error.WriteLine($"{command.Name}: {exception.Message}");
            return ExitCode.Failure;
        }
    }
}
