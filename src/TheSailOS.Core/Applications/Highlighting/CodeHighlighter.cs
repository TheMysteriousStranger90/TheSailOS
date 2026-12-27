namespace TheSailOS.Core.Applications.Highlighting;

/// <summary>For languages made of words, strings, numbers and comments.</summary>
internal sealed class CodeHighlighter(LanguageRules rules) : Highlighter
{
    private const int InComment = 1;

    private readonly HashSet<string> _keywords = new(rules.Keywords, StringComparer.Ordinal);

    public override int Highlight(string line, int state, ICollection<Token> tokens)
    {
        int i = 0;
        if (state == InComment && !SkipComment(line, ref i, 0, tokens))
        {
            return InComment;
        }

        while (i < line.Length)
        {
            char character = line[i];
            if (rules.BlockComment is { } block && StartsWith(line, i, block.Start))
            {
                int start = i;
                i += block.Start.Length;
                if (!SkipComment(line, ref i, start, tokens))
                {
                    return InComment;
                }
            }
            else if (rules.LineComment is { } comment && StartsWith(line, i, comment))
            {
                tokens.Add(new Token(i, line.Length - i, TokenKind.Comment));
                return Start;
            }
            else if (rules.Quotes.Contains(character, StringComparison.Ordinal))
            {
                int end = FindQuote(line, i);
                tokens.Add(new Token(i, end - i, IsBeforeColon(line, end) ? TokenKind.Name : TokenKind.Quoted));
                i = end;
            }
            else if (character == rules.VariableMark)
            {
                int end = i + 1;
                while (end < line.Length && (IsWord(line[end]) || (end == i + 1 && line[end] is '?' or '#' or '@')))
                {
                    end++;
                }

                tokens.Add(new Token(i, end - i, TokenKind.Name));
                i = end;
            }
            else if (IsWord(character))
            {
                int end = i;
                while (end < line.Length && (IsWord(line[end]) || (line[end] == '.' && char.IsAsciiDigit(character))))
                {
                    end++;
                }

                TokenKind? kind = char.IsAsciiDigit(character) ? TokenKind.Number
                    : _keywords.Contains(line[i..end]) ? TokenKind.Keyword
                    : IsBeforeColon(line, end) ? TokenKind.Name
                    : null;
                if (kind is { } known)
                {
                    tokens.Add(new Token(i, end - i, known));
                }

                i = end;
            }
            else
            {
                i++;
            }
        }

        return Start;
    }

    private static bool IsWord(char character) => char.IsLetterOrDigit(character) || character == '_';

    private static bool StartsWith(string line, int index, string text) => line.AsSpan(index).StartsWith(text, StringComparison.Ordinal);

    private static int FindQuote(string line, int start)
    {
        for (int i = start + 1; i < line.Length; i++)
        {
            if (line[i] == '\\')
            {
                i++;
            }
            else if (line[i] == line[start])
            {
                return i + 1;
            }
        }

        return line.Length;
    }

    private bool IsBeforeColon(string line, int end) => rules.ColonMakesName && line.AsSpan(end).TrimStart().StartsWith(":", StringComparison.Ordinal);

    /// <returns>Whether the comment ends in this line.</returns>
    private bool SkipComment(string line, ref int i, int start, ICollection<Token> tokens)
    {
        int end = line.IndexOf(rules.BlockComment!.Value.End, i, StringComparison.Ordinal);
        i = end < 0 ? line.Length : end + rules.BlockComment.Value.End.Length;
        if (i > start)
        {
            tokens.Add(new Token(start, i - start, TokenKind.Comment));
        }

        return end >= 0;
    }
}
