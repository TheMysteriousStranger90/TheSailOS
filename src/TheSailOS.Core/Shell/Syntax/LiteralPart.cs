namespace TheSailOS.Core.Shell.Syntax;

internal sealed record LiteralPart(string Text, bool IsQuoted) : WordPart(IsQuoted);
