namespace TheSailOS.Core.Applications.Highlighting;

internal sealed class MarkdownHighlighter : Highlighter
{
    private const int InCode = 1;
    private const string Fence = "```";

    public static MarkdownHighlighter Instance { get; } = new();

    public override int Highlight(string line, int state, ICollection<Token> tokens)
    {
        bool isFence = line.TrimStart().StartsWith(Fence, StringComparison.Ordinal);
        if (isFence || state == InCode)
        {
            Add(0, line.Length, TokenKind.Quoted);
            return isFence == (state == InCode) ? Start : InCode;
        }

        if (line.StartsWith('#'))
        {
            Add(0, line.Length, TokenKind.Heading);
            return Start;
        }

        string text = line.TrimStart();
        int indent = line.Length - text.Length;
        if (text.StartsWith("- ", StringComparison.Ordinal) || text.StartsWith("* ", StringComparison.Ordinal) || text.StartsWith("> ", StringComparison.Ordinal))
        {
            Add(indent, 1, TokenKind.Keyword);
            indent++;
        }

        for (int i = indent; i < line.Length; i++)
        {
            (string mark, TokenKind kind) = line[i] switch
            {
                '`' => ("`", TokenKind.Quoted),
                '*' when line.AsSpan(i).StartsWith("**") => ("**", TokenKind.Keyword),
                '[' => ("]", TokenKind.Name),
                _ => ("", TokenKind.Name),
            };
            int end = mark.Length > 0 ? line.IndexOf(mark, i + mark.Length, StringComparison.Ordinal) : -1;
            if (end > 0)
            {
                Add(i, end + mark.Length - i, kind);
                i = end + mark.Length - 1;
            }
        }

        return Start;

        void Add(int start, int length, TokenKind kind)
        {
            if (length > 0)
            {
                tokens.Add(new Token(start, length, kind));
            }
        }
    }
}
