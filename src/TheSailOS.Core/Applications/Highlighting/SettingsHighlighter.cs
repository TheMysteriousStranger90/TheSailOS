namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>For files with a name and a value in each line.</summary>
internal sealed class SettingsHighlighter : Highlighter
{
    public static SettingsHighlighter Instance { get; } = new();

    public override int Highlight(string line, int state, ICollection<Token> tokens)
    {
        string text = line.TrimStart();
        int indent = line.Length - text.Length;
        if (text.Length == 0)
        {
            return Start;
        }

        if (text[0] is '#' or ';')
        {
            tokens.Add(new Token(indent, text.Length, TokenKind.Comment));
        }
        else if (text[0] == '[')
        {
            tokens.Add(new Token(indent, text.Length, TokenKind.Heading));
        }
        else if (line.IndexOfAny(['=', ':']) is int separator && separator > indent)
        {
            tokens.Add(new Token(indent, separator - indent, TokenKind.Name));
            if (separator + 1 < line.Length)
            {
                tokens.Add(new Token(separator + 1, line.Length - separator - 1, TokenKind.Quoted));
            }
        }

        return Start;
    }
}
