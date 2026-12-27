using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Shell;

/// <summary>A shell on a temporary system. Answers to prompts are queued before a command runs.</summary>
internal sealed class ShellHarness : IDisposable, IUserPrompt
{
    private readonly Queue<string> _answers = new();
    private readonly StringWriter _output = new() { NewLine = "\n" };
    private readonly StringWriter _error = new() { NewLine = "\n" };

    public ShellHarness(bool withUsers = true, bool withCoreCommands = true)
    {
        Volume = new TemporarySystem(withUsers);
        Terminal = new ShellTerminal(_output, _error, this) { Screen = Screen };
        Runtime = new SystemRuntime(Volume.System, new FakeProbe(), Network, Sound, Keyboard, Disks);
        Registry = withCoreCommands ? Runtime.Commands : new CommandRegistry();
        Interpreter = withCoreCommands ? Runtime.Interpreter : new CommandInterpreter(Registry, Volume.System.Files, Runtime.Processes);
    }

    public TemporarySystem Volume { get; }

    public SailSystem System => Volume.System;

    public CommandInterpreter Interpreter { get; }

    public CommandRegistry Registry { get; }

    public SystemRuntime Runtime { get; }

    public FakeNetwork Network { get; } = new();

    public FakeDisks Disks { get; } = new();

    public FakeSound Sound { get; } = new();

    public FakeKeyboard Keyboard { get; } = new();

    /// <summary>What commands draw on.</summary>
    public FakeScreen Screen { get; } = new(80, 25);

    public ShellTerminal Terminal { get; }

    public ShellSession? Session { get; private set; }

    /// <summary>Everything the user has seen, including prompts but never the answers to secret ones.</summary>
    public string Seen => _output.ToString() + _error.ToString();

    public string Output => _output.ToString();

    public string Error => _error.ToString();

    public ShellHarness LogInAs(string name)
    {
        Session = new ShellSession(System.Users, name);
        return this;
    }

    public ShellSession? RunLogin(params string[] answers)
    {
        Answer(answers);
        return Session = new LoginFlow(System, Terminal).Run();
    }

    public int Execute(string line, params string[] answers)
    {
        Answer(answers);
        _output.GetStringBuilder().Clear();
        _error.GetStringBuilder().Clear();
        return Interpreter.Execute(line, Terminal, Session ?? throw new InvalidOperationException("Nobody is logged in."));
    }

    public string ReadLine(string label)
    {
        string answer = _answers.Dequeue();
        _output.WriteLine(label + answer);
        return answer;
    }

    public string ReadSecret(string label)
    {
        _output.WriteLine(label);
        return _answers.Dequeue();
    }

    public void Dispose()
    {
        _output.Dispose();
        _error.Dispose();
        foreach (TheSailOS.Core.Processes.SailProcess process in Runtime.Processes.Processes)
        {
            process.Cancel();
        }

        SpinWait.SpinUntil(() => Runtime.Processes.Processes.Count == 0, TimeSpan.FromSeconds(30));
        Volume.Dispose();
    }

    private void Answer(string[] answers)
    {
        Assert.Empty(_answers);
        foreach (string answer in answers)
        {
            _answers.Enqueue(answer);
        }
    }
}
