namespace TheSailOS.Core.Shell.Syntax;

internal sealed record IfBranch(ShellNode Condition, ShellNode Body);
