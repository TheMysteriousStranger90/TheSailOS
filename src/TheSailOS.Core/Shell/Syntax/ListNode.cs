namespace TheSailOS.Core.Shell.Syntax;

/// <summary>Commands one after another, separated by <c>;</c>, <c>&amp;</c> or line ends.</summary>
internal sealed record ListNode(IReadOnlyList<ListItem> Items) : ShellNode;
