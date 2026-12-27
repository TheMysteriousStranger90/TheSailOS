namespace TheSailOS.Core.Shell.Execution;

/// <summary>How the shell goes on after a command.</summary>
public enum ShellFlow
{
    Next,
    Break,
    Continue,
    Exit,
}
