namespace TheSailOS.Core.Shell;

/// <summary>Asks the user something while a command runs.</summary>
public interface IUserPrompt
{
    string ReadLine(string label);

    /// <summary>Reads a password without showing it. It must not end up in the history or a log.</summary>
    string ReadSecret(string label);
}
