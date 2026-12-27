namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>For XML and HTML.</summary>
internal sealed class MarkupHighlighter : Highlighter
{
    private const int InComment = 1;
    private const int InTag = 2;
    private const string CommentStart = "<!--";
    private const string CommentEnd = "-->";

    public static MarkupHighlighter Instance { get; } = new();

    public override int Highlight(string line, int state, ICollection<Token> tokens)
    {
        int i = 0;
        while (i < line.Length)
        {
            if (state == InComment || line.AsSpan(i).StartsWith(CommentStart, StringComparison.Ordinal))
            {
                int end = line.IndexOf(CommentEnd, i, StringComparison.Ordinal);
                int next = end < 0 ? line.Length : end + CommentEnd.Length;
                tokens.Add(new Token(i, next - i, TokenKind.Comment));
                i = next;
                state = end < 0 ? InComment : Start;
            }
            else if (state == InTag)
            {
                state = ReadInTag(line, ref i, tokens);
            }
            else if (line[i] == '<')
            {
                int end = i + 1;
                while (end < line.Length && (IsName(line[end]) || line[end] is '/' or '?' or '!'))
                {
                    end++;
                }

                tokens.Add(new Token(i, end - i, TokenKind.Keyword));
                i = end;
                state = InTag;
            }
            else
            {
                i++;
            }
        }

        return state;
    }

    private static int ReadInTag(string line, ref int i, ICollection<Token> tokens)
    {
        int start = i;
        switch (line[i])
        {
            case '>':
            case '/' or '?' when i + 1 < line.Length && line[i + 1] == '>':
                i = line.IndexOf('>', i) + 1;
                tokens.Add(new Token(start, i - start, TokenKind.Keyword));
                return Start;

            case '"' or '\'':
                int end = line.IndexOf(line[i], i + 1);
                i = end < 0 ? line.Length : end + 1;
                tokens.Add(new Token(start, i - start, TokenKind.Quoted));
                return InTag;

            default:
                while (i < line.Length && IsName(line[i]))
                {
                    i++;
                }

                if (i > start)
                {
                    tokens.Add(new Token(start, i - start, TokenKind.Name));
                }
                else
                {
                    i++;
                }

                return InTag;
        }
    }

    private static bool IsName(char character) => char.IsLetterOrDigit(character) || character is '-' or '_' or ':' or '.';
}
