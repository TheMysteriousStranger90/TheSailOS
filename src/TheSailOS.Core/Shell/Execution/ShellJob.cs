using TheSailOS.Core.Processes;
using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>A command running in the background. Its output is kept until somebody wants it.</summary>
#pragma warning disable CA1001 // The buffer is only memory; there is nothing to release.
public sealed class ShellJob
#pragma warning restore CA1001
{
    private readonly OutputBuffer _output = new();
    private readonly SailProcess _process;

    internal ShellJob(int id, string text, ShellSession session, CommandInterpreter interpreter, ShellNode node, ShellFrame frame)
    {
        Id = id;
        Text = text;

        ShellSession inner = session.Fork();
        ShellFrame innerFrame = CommandInterpreter.CreateFrame(frame.Name, frame.Arguments, frame);
        string name = text.Split(' ', 2)[0];
        _process = interpreter.Processes.Start(name, session.UserName, ProcessKind.Job, process =>
        {
            var terminal = new ShellTerminal(_output, _output, new BackgroundPrompt())
            {
                IsInteractive = false,
                IsInterrupted = () => process.IsCancelled || !session.IsActive,
            };
            ExitCode = Shell.ExitCode.Interrupted;
            ExitCode = interpreter.Run(node, terminal, inner, innerFrame);
        });
    }

    public int Id { get; }

    public string Text { get; }

    public bool IsFinished => _process.IsFinished;

    /// <summary>Valid once the job is finished.</summary>
    public int ExitCode
    {
        get => _process.Failure is null ? field : Shell.ExitCode.Failure;
        private set;
    }

    /// <summary>What the job printed. Valid once it is finished.</summary>
    public string Output => !IsFinished ? "" : _process.Failure is { } failure ? $"{_output}{failure.Message}\n" : _output.ToString();

    /// <summary>Asks the job to stop. It does so before its next command.</summary>
    public void Cancel() => _process.Cancel();
}
