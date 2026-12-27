namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>for name in words; do body; done</c>.</summary>
internal sealed record ForNode(string Variable, IReadOnlyList<ShellWord> Words, ShellNode Body) : ShellNode;
