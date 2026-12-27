namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>$((expression))</c>.</summary>
internal sealed record ArithmeticPart(string Expression, bool IsQuoted) : WordPart(IsQuoted);
