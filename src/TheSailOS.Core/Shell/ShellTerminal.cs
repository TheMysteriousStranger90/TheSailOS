using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Shell;

/// <summary>Where a shell writes and what it asks through.</summary>
public sealed record ShellTerminal(TextWriter Output, TextWriter Error, IUserPrompt Prompt)
{
    /// <summary>What a pipe or <c>&lt;</c> brings in, or <see langword="null"/>. Commands never wait for the keyboard here.</summary>
    public TextReader? Input { get; init; }

    /// <summary>The screen for commands that draw or read keys themselves, or <see langword="null"/> in the background.</summary>
    public ILineScreen? Screen { get; init; }

    /// <summary>Whether the output goes to the screen.</summary>
    public bool IsInteractive { get; init; } = true;

    /// <summary>Whether the user pressed Ctrl+C or ended the job.</summary>
    public Func<bool> IsInterrupted { get; init; } = static () => false;

    /// <summary>Called between commands and inside long loops.</summary>
    /// <exception cref="OperationCanceledException">The user wants to stop.</exception>
    public void ThrowIfInterrupted()
    {
        if (IsInterrupted())
        {
            throw new OperationCanceledException();
        }
    }

    /// <summary>Asks for a yes. Anything but "yes" means no.</summary>
    public bool Confirm(string question) =>
        Prompt.ReadLine($"{question} Type yes to continue: ").Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);
}
