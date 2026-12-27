using System.Text;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Lua;

/// <summary>
/// Lets a script on another thread use the terminal of a shell. In the kernel a console belongs to the thread of its shell:
/// what any other one writes appears nowhere, and it cannot see the keys. So the shell writes, asks and looks for Ctrl+C for
/// the script while it waits for it.
/// </summary>
internal sealed class TerminalRelay : IUserPrompt
{
    /// <summary>A script that prints faster than the screen can show has to wait.</summary>
    private const int MaximumWaiting = 64 * 1024;
    private const int MillisecondsForLook = 50;

    private readonly ShellTerminal _terminal;
    private readonly object _lock = new();
    private readonly Queue<(TextWriter Target, string Text)> _written = [];
    private int _length;
    private (string Label, bool IsSecret)? _question;
    private string? _answer;
    private bool _isDone;
    private volatile bool _isInterrupted;

    public TerminalRelay(ShellTerminal terminal)
    {
        _terminal = terminal;
        Terminal = terminal with
        {
            Output = new Writer(this, terminal.Output),
            Error = new Writer(this, terminal.Error),
            Prompt = this,
            Screen = null,
            IsInterrupted = () => _isInterrupted,
        };
    }

    /// <summary>For the script.</summary>
    public ShellTerminal Terminal { get; }

    /// <summary>The script has ended.</summary>
    public void Finish()
    {
        lock (_lock)
        {
            _isDone = true;
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>Works for the script until it has ended. To be called by the thread of the shell.</summary>
    public void Serve()
    {
        while (true)
        {
            List<(TextWriter Target, string Text)> written;
            (string Label, bool IsSecret)? question;
            lock (_lock)
            {
                if (_written.Count == 0 && _question is null && !_isDone)
                {
                    Monitor.Wait(_lock, MillisecondsForLook);
                }

                written = [.. _written];
                _written.Clear();
                _length = 0;
                question = _question;
                if (written.Count == 0 && question is null && _isDone)
                {
                    return;
                }

                Monitor.PulseAll(_lock);
            }

            foreach ((TextWriter target, string text) in written)
            {
                target.Write(text);
            }

            if (question is { } asked)
            {
                Answer(asked.Label, asked.IsSecret);
            }
            else if (!_isInterrupted && _terminal.IsInterrupted())
            {
                Interrupt();
            }
        }
    }

    public string ReadLine(string label) => Ask(label, isSecret: false);

    public string ReadSecret(string label) => Ask(label, isSecret: true);

    private void Answer(string label, bool isSecret)
    {
        string? answer = null;
        try
        {
            answer = isSecret ? _terminal.Prompt.ReadSecret(label) : _terminal.Prompt.ReadLine(label);
        }
        catch (OperationCanceledException)
        {
            _isInterrupted = true;
        }

        lock (_lock)
        {
            _question = null;
            _answer = answer;
            Monitor.PulseAll(_lock);
        }
    }

    private void Interrupt()
    {
        lock (_lock)
        {
            _isInterrupted = true;
            Monitor.PulseAll(_lock);
        }
    }

    private string Ask(string label, bool isSecret)
    {
        lock (_lock)
        {
            _question = (label, isSecret);
            Monitor.PulseAll(_lock);
            while (_question is not null)
            {
                Monitor.Wait(_lock);
            }

            return _answer ?? throw new OperationCanceledException();
        }
    }

    private void Write(TextWriter target, string text)
    {
        lock (_lock)
        {
            while (_length > MaximumWaiting && !_isInterrupted)
            {
                Monitor.Wait(_lock);
            }

            _written.Enqueue((target, text));
            _length += text.Length;
            Monitor.PulseAll(_lock);
        }
    }

    private sealed class Writer(TerminalRelay relay, TextWriter target) : TextWriter
    {
        public override Encoding Encoding => target.Encoding;

        public override void Write(char value) => relay.Write(target, value.ToString());

        public override void Write(string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                relay.Write(target, value);
            }
        }

        public override void Write(char[] buffer, int index, int count) => relay.Write(target, new string(buffer, index, count));

        public override void WriteLine(string? value) => relay.Write(target, value + target.NewLine);
    }
}
