namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>if a; then b; elif c; then d; else e; fi</c>.</summary>
internal sealed record IfNode(IReadOnlyList<IfBranch> Branches, ShellNode? Otherwise) : ShellNode;
