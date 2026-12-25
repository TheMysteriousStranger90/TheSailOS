namespace TheSailOS.Core.Shell;

/// <summary>Runs one command line and turns every failure into a message and an exit code.</summary>
public sealed class CommandInterpreter(CommandRegistry registry)
{
    public int Execute(string line, ShellTerminal terminal, ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(session);
        TextWriter error = terminal.Error;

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

        if (command.RequiresAdministrator && !session.Identity.IsAdministrator)
        {
            error.WriteLine($"{command.Name}: only an administrator can do this");
            return ExitCode.Denied;
        }

        var context = new CommandContext([.. tokens.Skip(1)], terminal, session);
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
        catch (UnauthorizedAccessException exception)
        {
            context.Error.WriteLine($"{command.Name}: {exception.Message}");
            return ExitCode.Denied;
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
