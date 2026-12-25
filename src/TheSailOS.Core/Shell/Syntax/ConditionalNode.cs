namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>left &amp;&amp; right</c> or <c>left || right</c>.</summary>
internal sealed record ConditionalNode(ShellNode Left, ShellNode Right, bool RunsAfterSuccess) : ShellNode;
