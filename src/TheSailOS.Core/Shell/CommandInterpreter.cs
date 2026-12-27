using System.Text;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell.Execution;
using TheSailOS.Core.Shell.Syntax;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Shell;

/// <summary>Runs command lines and scripts and turns every failure into a message and an exit code.</summary>
public sealed class CommandInterpreter(CommandRegistry registry, FileService files, ProcessTable processes)
{
    private const int MaximumDepth = 16;

    /// <summary>Where background jobs are started.</summary>
    public ProcessTable Processes => processes;

    /// <summary>Finds commands that only this user has.</summary>
    internal Func<ShellSession, string, IShellCommand?>? FindOther { get; set; }

    /// <summary>Runs what a user typed.</summary>
    /// <param name="text">One or more lines.</param>
    /// <param name="terminal">Where the commands write.</param>
    /// <param name="session">Who runs them.</param>
    /// <param name="frame">Receives how the commands ended; <see langword="null"/> if nobody wants to know.</param>
    public int Execute(string text, ShellTerminal terminal, ShellSession session, ShellFrame? frame = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(session);

        frame ??= new ShellFrame("sail", [], depth: 0);
        try
        {
            return Run(ShellParser.Parse(text), terminal, session, frame);
        }
        catch (ShellSyntaxException exception)
        {
            terminal.Error.WriteLine(exception.Message);
            return session.LastExitCode = ExitCode.InvalidUsage;
        }
        catch (OperationCanceledException)
        {
            terminal.Error.WriteLine("Interrupted.");
            return session.LastExitCode = ExitCode.Interrupted;
        }
#pragma warning disable CA1031 // The outermost boundary: the shell must survive its own mistakes too.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            terminal.Error.WriteLine(exception.Message);
            return session.LastExitCode = ExitCode.Failure;
        }
    }

    /// <summary>Runs the script <paramref name="name"/> in a copy of the session: its variables and directory do not affect the caller.</summary>
    internal int RunScript(
        string name, IReadOnlyList<string> arguments, ShellTerminal terminal, ShellSession session, ShellFrame caller, bool mustBeExecutable)
    {
        SailPath path = session.Resolve(name);
        if (mustBeExecutable)
        {
            files.RequireExecutable(session.Identity, path);
        }

        return RunFile(path, terminal, session.Fork(), CreateFrame(name, arguments, caller));
    }

    /// <summary>Runs the script <paramref name="name"/> as if its lines had been typed.</summary>
    internal int RunHere(string name, IReadOnlyList<string> arguments, ShellTerminal terminal, ShellSession session, ShellFrame caller) =>
        RunFile(session.Resolve(name), terminal, session, CreateFrame(name, arguments, caller));

    internal int Run(ShellNode node, ShellTerminal terminal, ShellSession session, ShellFrame frame) =>
        new ShellExecutor(this, registry, files, session, frame).Run(node, terminal);

    internal static ShellFrame CreateFrame(string name, IReadOnlyList<string> arguments, ShellFrame caller) =>
        caller.Depth < MaximumDepth
            ? new ShellFrame(name, arguments, caller.Depth + 1)
            : throw new ShellException($"Scripts and substitutions can be nested at most {MaximumDepth} times.");

    private int RunFile(SailPath path, ShellTerminal terminal, ShellSession session, ShellFrame frame)
    {
        ListNode script;
        try
        {
            script = ShellParser.Parse(Encoding.UTF8.GetString(files.ReadAllBytes(session.Identity, path)));
        }
        catch (ShellSyntaxException exception)
        {
            terminal.Error.WriteLine($"{path.Name}, line {exception.Line}: {exception.Message}");
            return ExitCode.InvalidUsage;
        }

        int exitCode = Run(script, terminal, session, frame);
        return frame.ExitCode ?? exitCode;
    }
}
