namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>$name</c>, <c>${name}</c> or one of <c>$? $# $@ $* $0 ... $9</c>.</summary>
internal sealed record VariablePart(string Name, bool IsQuoted) : WordPart(IsQuoted);
