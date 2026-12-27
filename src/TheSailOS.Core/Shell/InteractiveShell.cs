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

    /// <summary>Runs one command after the other until the session ends.</summary>
    /// <param name="session">The user.</param>
    /// <param name="starting">Called when a command was typed.</param>
    /// <param name="finished">Called with its exit code, or <see langword="null"/> if there was nothing to run.</param>
    /// <param name="failed">Called with an error the shell itself did not expect. It goes on.</param>
    public void Run(ShellSession session, Action starting, Action<int?> finished, Action<Exception> failed)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(finished);
        ArgumentNullException.ThrowIfNull(failed);

        Guard(() => Start(session));
        while (session.IsActive)
        {
            Guard(() => finished(RunOne(session, starting)));
        }

        void Guard(Action action)
        {
            try
            {
                action();
            }
#pragma warning disable CA1031 // The outermost boundary of the thread: the kernel would run on without this console.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                failed(exception);
            }
        }
    }

    /// <summary>Reads one command, which can take several lines, and runs it.</summary>
    /// <param name="session">The user.</param>
    /// <param name="starting">Called when the command was typed.</param>
    /// <returns>Its exit code, or <see langword="null"/> if there was nothing to run.</returns>
    public int? RunOne(ShellSession session, Action? starting = null)
    {
        ArgumentNullException.ThrowIfNull(session);

        string? command;
        try
        {
            command = ReadCommand(session);
        }
        catch (OperationCanceledException)
        {
            // Somebody ended the session.
            return null;
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        starting?.Invoke();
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
                (typed, cursor) => _completer.Complete(typed, cursor, session),
                () => TakeMessage(session));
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

    /// <summary>The next thing to tell the user: a message, or the result of a finished job.</summary>
    /// <exception cref="OperationCanceledException">The session was ended while the user was typing.</exception>
    private static string? TakeMessage(ShellSession session)
    {
        if (!session.IsActive)
        {
            throw new OperationCanceledException();
        }

        if (session.Messages.TryDequeue(out string? message))
        {
            return message;
        }

        if (session.Jobs.Jobs.FirstOrDefault(job => job.IsFinished) is not { } finished)
        {
            return null;
        }

        session.Jobs.Remove(finished);
        return $"[{finished.Id}] finished with {finished.ExitCode}: {finished.Text}\n{finished.Output}";
    }
}
