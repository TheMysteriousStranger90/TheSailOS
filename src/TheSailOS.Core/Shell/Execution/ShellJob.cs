using TheSailOS.Core.Shell.Syntax;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>A command running in the background on its own thread. Its output is kept until somebody wants it.</summary>
#pragma warning disable CA1001 // The buffer is only memory; there is nothing to release.
public sealed class ShellJob
#pragma warning restore CA1001
{
    /// <summary>The kernel has no guard at the end of a stack, so there is more room than the default 256 KiB.</summary>
    private const int StackSize = 1024 * 1024;

    private readonly OutputBuffer _output = new();
    private readonly Thread _thread;
    private volatile bool _isCancelled;
    private volatile bool _isFinished;

    internal ShellJob(int id, string text, ShellSession session, CommandInterpreter interpreter, ShellNode node, ShellFrame frame)
    {
        Id = id;
        Text = text;

        ShellSession inner = session.Fork();
        ShellFrame innerFrame = CommandInterpreter.CreateFrame(frame.Name, frame.Arguments, frame);
        var terminal = new ShellTerminal(_output, _output, new BackgroundPrompt())
        {
            IsInteractive = false,
            IsInterrupted = () => _isCancelled || !session.IsActive,
        };
        _thread = new Thread(() => Run(() => interpreter.Run(node, terminal, inner, innerFrame)), StackSize) { IsBackground = true };
    }

    public int Id { get; }

    public string Text { get; }

    public bool IsFinished => _isFinished;

    /// <summary>Valid once the job is finished.</summary>
    public int ExitCode { get; private set; }

    /// <summary>What the job printed. Valid once it is finished.</summary>
    public string Output => _isFinished ? _output.ToString() : "";

    /// <summary>Asks the job to stop. It does so before its next command.</summary>
    public void Cancel() => _isCancelled = true;

    internal void Start() => _thread.Start();

    private void Run(Func<int> body)
    {
        try
        {
            ExitCode = body();
        }
        catch (OperationCanceledException)
        {
            ExitCode = Shell.ExitCode.Interrupted;
        }
#pragma warning disable CA1031 // The end of the thread: nobody else can report the failure.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            ExitCode = Shell.ExitCode.Failure;
            _output.WriteLine(exception.Message);
        }
        finally
        {
            _isFinished = true;
        }
    }

    private sealed class BackgroundPrompt : IUserPrompt
    {
        public string ReadLine(string label) => throw Refuse();

        public string ReadSecret(string label) => throw Refuse();

        private static InvalidOperationException Refuse() => new("a background job cannot ask questions");
    }
}
