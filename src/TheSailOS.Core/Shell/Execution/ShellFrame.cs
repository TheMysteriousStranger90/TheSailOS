namespace TheSailOS.Core.Shell.Execution;

/// <summary>One running script, or the command line itself.</summary>
/// <param name="name"><c>$0</c>.</param>
/// <param name="arguments"><c>$1</c>, <c>$2</c> and so on.</param>
/// <param name="depth">How many scripts and substitutions are around this one.</param>
public sealed class ShellFrame(string name, IReadOnlyList<string> arguments, int depth)
{
    public string Name => name;

    public IReadOnlyList<string> Arguments => arguments;

    public int Depth => depth;

    /// <summary>Whether <c>exit</c> leaves only this script and not the session.</summary>
    public bool IsScript => depth > 0;

    public int LoopDepth { get; internal set; }

    public ShellFlow Flow { get; internal set; }

    /// <summary>What <c>exit</c> was given.</summary>
    public int? ExitCode { get; internal set; }

    /// <summary>
    /// A command that asks for passwords was called with arguments it does not take. They could be a password,
    /// so the line must not get into the history.
    /// </summary>
    public bool MayContainPassword { get; internal set; }
}
