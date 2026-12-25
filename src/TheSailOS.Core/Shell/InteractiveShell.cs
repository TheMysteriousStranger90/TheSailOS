using TheSailOS.Core.Shell.Editing;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Shell.Syntax;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell;

/// <summary>The dialogue with a logged-in user: prompt, line editor, history, background jobs.</summary>
/// <param name="interpreter">Runs the commands.</param>
/// <param name="registry">The commands, for completion.</param>
/// <param name="files">The files of the user.</param>
/// <param name="terminal">Where commands write.</param>
/// <param name="screen">Where the line is edited.</param>
/// <param name="writePrompt">Writes the prompt in its colour.</param>
public sealed class InteractiveShell(
    CommandInterpreter interpreter,
    CommandRegistry registry,
    FileService files,
    ShellTerminal terminal,
    ILineScreen screen,
    Action<string> writePrompt)
{
    private readonly LineEditor _editor = new(screen);
    private readonly CommandCompleter _completer = new(registry, files);

    /// <summary>Loads what the user kept from earlier sessions and runs <c>~/.profile</c>.</summary>
    public void Start(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        try
        {
            UserShellFiles.Load(files, session);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            terminal.Error.WriteLine($"Aliases and history could not be read: {exception.Message}");
        }

        if (UserShellFiles.Exists(files, session, UserShellFiles.Profile))
        {
            interpreter.Execute($"source {UserShellFiles.Profile}", terminal, session);
        }
    }

    /// <summary>Reads one command, which can take several lines, and runs it.</summary>
    /// <returns>Its exit code, or <see langword="null"/> if there was nothing to run.</returns>
    public int? RunOne(ShellSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        ReportFinishedJobs(session);
        if (ReadCommand(session) is not { } command || string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var frame = new ShellFrame("sail", [], depth: 0);
        int exitCode = interpreter.Execute(command, terminal, session, frame);
        Remember(command, exitCode, frame, session);
        return exitCode;
    }

    private string? ReadCommand(ShellSession session)
    {
        string text = "";
        string prompt = $"{session.UserName} {session.DisplayDirectory}> ";
        while (true)
        {
            string shown = prompt;
            string? line = _editor.ReadLine(
                () => writePrompt(shown),
                session.History.Entries,
                (typed, cursor) => _completer.Complete(typed, cursor, session));
            if (line is null)
            {
                return null;
            }

            text += line;
            try
            {
                ShellParser.Parse(text);
                return text;
            }
            catch (ShellSyntaxException exception) when (exception.IsIncomplete)
            {
                text += "\n";
                prompt = "> ";
            }
            catch (ShellSyntaxException)
            {
                // The interpreter reports it.
                return text;
            }
        }
    }

    /// <summary>
    /// Adds a command to the history. Kept out of it: lines that start with a space, and lines that may contain
    /// a password. An unknown command is not written to the disk: it could be a password typed in the wrong place.
    /// </summary>
    private void Remember(string command, int exitCode, ShellFrame frame, ShellSession session)
    {
        bool isPrivate = command[0] == ' ' || frame.MayContainPassword;
        if (isPrivate || command.Contains('\n', StringComparison.Ordinal) || !session.IsActive || !session.History.Add(command))
        {
            return;
        }

        if (exitCode == ExitCode.CommandNotFound)
        {
            return;
        }

        try
        {
            UserShellFiles.AppendHistory(files, session, command);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The history is a convenience; a full disk must not turn every command into an error.
        }
    }

    private void ReportFinishedJobs(ShellSession session)
    {
        foreach (ShellJob job in session.Jobs.Jobs.Where(job => job.IsFinished))
        {
            session.Jobs.Remove(job);
            terminal.Output.WriteLine($"[{job.Id}] finished with {job.ExitCode}: {job.Text}");
            terminal.Output.Write(job.Output);
        }
    }
}
