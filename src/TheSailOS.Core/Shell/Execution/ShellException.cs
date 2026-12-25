namespace TheSailOS.Core.Shell.Execution;

/// <summary>A command could not be started, for example because a substitution failed.</summary>
public sealed class ShellException(string message) : Exception(message);
