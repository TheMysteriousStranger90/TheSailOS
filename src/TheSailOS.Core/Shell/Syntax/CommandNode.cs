namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>name=value command arguments</c>, where either half may be missing.</summary>
internal sealed record CommandNode(IReadOnlyList<Assignment> Assignments, IReadOnlyList<ShellWord> Words) : ShellNode;
