namespace TheSailOS.Core.Shell.Syntax;

/// <summary><c>$(commands)</c>: replaced by what the commands print.</summary>
internal sealed record SubstitutionPart(ShellNode Commands, bool IsQuoted) : WordPart(IsQuoted);
