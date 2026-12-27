namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>while condition; do body; done</c>.</summary>
internal sealed record WhileNode(ShellNode Condition, ShellNode Body) : ShellNode;
