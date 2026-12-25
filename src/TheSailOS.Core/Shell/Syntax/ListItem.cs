namespace TheSailOS.Core.Shell.Syntax;

/// <param name="Node">What to run.</param>
/// <param name="IsBackground">It was followed by <c>&amp;</c>.</param>
/// <param name="Text">How it was typed, for the list of jobs.</param>
internal sealed record ListItem(ShellNode Node, bool IsBackground, string Text);
