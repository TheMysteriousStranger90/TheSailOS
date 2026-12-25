namespace TheSailOS.Core.Shell.Syntax;

/// <param name="message">What is wrong.</param>
/// <param name="line">The line, counted from 1.</param>
/// <param name="isIncomplete">More text could still make it right, for example after an open quote.</param>
public sealed class ShellSyntaxException(string message, int line, bool isIncomplete) : FormatException(message)
{
    public int Line { get; } = line;

    public bool IsIncomplete { get; } = isIncomplete;
}
