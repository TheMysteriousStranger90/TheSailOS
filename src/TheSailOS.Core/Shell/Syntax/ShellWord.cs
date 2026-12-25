namespace TheSailOS.Core.Shell.Syntax;

internal sealed record ShellWord(IReadOnlyList<WordPart> Parts)
{
    /// <summary>The text of a word without quotes and substitutions, or <see langword="null"/>. Only such words are keywords and aliases.</summary>
    public string? PlainText => Parts is [LiteralPart { IsQuoted: false } literal] ? literal.Text : null;
}
