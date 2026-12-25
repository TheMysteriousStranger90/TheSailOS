namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>a | b | c</c>.</summary>
internal sealed record PipelineNode(IReadOnlyList<ShellNode> Stages) : ShellNode;
