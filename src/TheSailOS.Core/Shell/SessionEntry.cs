namespace TheSailOS.Core.Shell;

/// <summary>An open session with what is worth knowing about it.</summary>
public sealed class SessionEntry(int id, ShellSession session, int console, DateTimeOffset started)
{
    public int Id => id;

    public ShellSession Session => session;

    /// <summary>The console it runs on: 1 is Alt+F1.</summary>
    public int Console => console;

    public DateTimeOffset Started { get; } = started;

    public DateTimeOffset LastActivity { get; internal set; } = started;

    public int CommandCount { get; internal set; }
}
