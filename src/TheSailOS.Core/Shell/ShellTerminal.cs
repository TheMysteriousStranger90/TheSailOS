namespace TheSailOS.Core.Shell;

/// <summary>Where a shell writes and what it asks through.</summary>
public sealed record ShellTerminal(TextWriter Output, TextWriter Error, IUserPrompt Prompt)
{
    /// <summary>Asks for a yes. Anything but "yes" means no.</summary>
    public bool Confirm(string question) =>
        Prompt.ReadLine($"{question} Type yes to continue: ").Trim().Equals("yes", StringComparison.OrdinalIgnoreCase);
}
