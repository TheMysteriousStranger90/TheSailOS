namespace TheSailOS.Core.Shell.Syntax;

/// <summary>A piece of a word. Quoted pieces are neither split at spaces nor used as file name patterns.</summary>
internal abstract record WordPart(bool IsQuoted);
