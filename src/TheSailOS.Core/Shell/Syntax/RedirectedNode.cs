namespace TheSailOS.Core.Shell.Syntax;

/// <summary>Anything that reads from or writes to files: <c>command &lt; in &gt; out</c>.</summary>
internal sealed record RedirectedNode(ShellNode Node, IReadOnlyList<Redirection> Redirections) : ShellNode;
