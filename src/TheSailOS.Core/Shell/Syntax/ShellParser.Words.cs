using System.Text;

namespace TheSailOS.Core.Shell.Syntax;

internal sealed partial class ShellParser
{
    private const char End = '\0';

    private bool IsAtEnd => _position >= _text.Length;

    private char Current => IsAtEnd ? End : _text[_position];

    /// <summary>Whether a text can name a variable.</summary>
    public static bool IsName(string text) =>
        text.Length > 0 && IsNameStart(text[0]) && text.All(IsNameCharacter);

    private static bool IsNameStart(char character) => char.IsAsciiLetter(character) || character == '_';

    private static bool IsNameCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character == '_';

    private static bool EndsWord(char character) =>
        char.IsWhiteSpace(character) || character is '|' or '&' or ';' or '<' or '>' or '(' or ')';

    private ShellWord? TryParseWord()
    {
        SkipSpaces();
        if (IsAtEnd || EndsWord(Current))
        {
            return null;
        }

        var parts = new List<WordPart>();
        var literal = new StringBuilder();
        while (!IsAtEnd && !EndsWord(Current))
        {
            switch (Current)
            {
                case '\'':
                    Flush(parts, literal, isQuoted: false);
                    parts.Add(new LiteralPart(TakeSingleQuoted(), IsQuoted: true));
                    break;

                case '"':
                    Flush(parts, literal, isQuoted: false);
                    ParseDoubleQuoted(parts);
                    break;

                case '\\':
                    if (_position + 1 >= _text.Length)
                    {
                        throw Incomplete("Nothing follows the final \\.");
                    }

                    Flush(parts, literal, isQuoted: false);
                    if (_text[_position + 1] != '\n')
                    {
                        parts.Add(new LiteralPart(_text[_position + 1].ToString(), IsQuoted: true));
                    }

                    _position += 2;
                    break;

                case '$' when TryParseSubstitution(isQuoted: false) is { } part:
                    Flush(parts, literal, isQuoted: false);
                    parts.Add(part);
                    break;

                default:
                    literal.Append(Current);
                    _position++;
                    break;
            }
        }

        Flush(parts, literal, isQuoted: false);
        return new ShellWord(parts);
    }

    private static void Flush(List<WordPart> parts, StringBuilder literal, bool isQuoted)
    {
        if (literal.Length > 0)
        {
            parts.Add(new LiteralPart(literal.ToString(), isQuoted));
            literal.Clear();
        }
    }

    private string TakeSingleQuoted()
    {
        int end = _text.IndexOf('\'', _position + 1);
        if (end < 0)
        {
            throw Incomplete("Missing closing '.");
        }

        string text = _text[(_position + 1)..end];
        _position = end + 1;
        return text;
    }

    private void ParseDoubleQuoted(List<WordPart> parts)
    {
        int before = parts.Count;
        var literal = new StringBuilder();
        _position++;

        while (Current != '"' || IsAtEnd)
        {
            if (IsAtEnd)
            {
                throw Incomplete("Missing closing \".");
            }

            if (Current == '\\' && _position + 1 < _text.Length && _text[_position + 1] is ('"' or '\\' or '$'))
            {
                literal.Append(_text[_position + 1]);
                _position += 2;
            }
            else if (Current == '$' && TryParseSubstitution(isQuoted: true) is { } part)
            {
                Flush(parts, literal, isQuoted: true);
                parts.Add(part);
            }
            else
            {
                literal.Append(Current);
                _position++;
            }
        }

        _position++;
        Flush(parts, literal, isQuoted: true);
        if (parts.Count == before)
        {
            // "" is an argument too.
            parts.Add(new LiteralPart("", IsQuoted: true));
        }
    }

    /// <returns><see langword="null"/> if the dollar sign stands for itself.</returns>
    private WordPart? TryParseSubstitution(bool isQuoted)
    {
        if (TryTake("$(("))
        {
            int end = FindArithmeticEnd();
            string expression = _text[_position..end];
            _position = end + 2;
            return new ArithmeticPart(expression, isQuoted);
        }

        if (TryTake("$("))
        {
            ListNode commands = ParseList();
            if (!TryTake(')'))
            {
                throw IsAtEnd ? Incomplete("Missing closing ).") : Unexpected();
            }

            return new SubstitutionPart(commands, isQuoted);
        }

        if (TryTake("${"))
        {
            int end = _text.IndexOf('}', _position);
            if (end < 0)
            {
                throw Incomplete("Missing closing }.");
            }

            string name = _text[_position..end];
            if (!IsName(name) && !IsSpecialName(name))
            {
                throw Error($"'{name}' is not a variable name.");
            }

            _position = end + 1;
            return new VariablePart(name, isQuoted);
        }

        int start = _position + 1;
        int stop = start;
        if (stop < _text.Length && IsNameStart(_text[stop]))
        {
            while (stop < _text.Length && IsNameCharacter(_text[stop]))
            {
                stop++;
            }
        }
        else if (stop < _text.Length && IsSpecialName(_text[stop].ToString()))
        {
            stop++;
        }

        if (stop == start)
        {
            return null;
        }

        _position = stop;
        return new VariablePart(_text[start..stop], isQuoted);
    }

    private static bool IsSpecialName(string name) =>
        name.Length == 1 && (char.IsAsciiDigit(name[0]) || name[0] is '?' or '#' or '@' or '*');

    private int FindArithmeticEnd()
    {
        int open = 0;
        for (int i = _position; i < _text.Length; i++)
        {
            if (_text[i] == '(')
            {
                open++;
            }
            else if (_text[i] == ')' && open > 0)
            {
                open--;
            }
            else if (_text[i] == ')')
            {
                return i + 1 < _text.Length && _text[i + 1] == ')' ? i : throw Error("Missing closing )).");
            }
        }

        throw Incomplete("Missing closing )).");
    }

    /// <summary>Takes <c>name=</c> if that is what comes next.</summary>
    private string? TryTakeAssignmentName()
    {
        SkipSpaces();
        int end = _position;
        while (end < _text.Length && IsNameCharacter(_text[end]))
        {
            end++;
        }

        if (end == _position || !IsNameStart(_text[_position]) || end >= _text.Length || _text[end] != '=')
        {
            return null;
        }

        string name = _text[_position..end];
        _position = end + 1;
        return name;
    }

    /// <summary>The next word if it could be a keyword: lower-case letters and nothing else.</summary>
    private string? PeekKeyword()
    {
        SkipSpaces();
        int end = _position;
        while (end < _text.Length && char.IsAsciiLetterLower(_text[end]))
        {
            end++;
        }

        return end > _position && (end == _text.Length || EndsWord(_text[end])) ? _text[_position..end] : null;
    }

    private bool Matches(string text) => string.CompareOrdinal(_text, _position, text, 0, text.Length) == 0;

    private bool TryTake(string text)
    {
        if (!Matches(text))
        {
            return false;
        }

        _position += text.Length;
        return true;
    }

    private bool TryTake(char character)
    {
        SkipSpaces();
        if (IsAtEnd || Current != character)
        {
            return false;
        }

        _position++;
        return true;
    }

    private void SkipSpaces()
    {
        while (!IsAtEnd)
        {
            if (Matches("\\\n"))
            {
                _position += 2;
            }
            else if (Current != '\n' && char.IsWhiteSpace(Current))
            {
                _position++;
            }
            else if (Current == '#' && (_position == 0 || EndsWord(_text[_position - 1])))
            {
                int end = _text.IndexOf('\n', _position);
                _position = end < 0 ? _text.Length : end;
            }
            else
            {
                return;
            }
        }
    }

    private void SkipLineEnds()
    {
        SkipSpaces();
        while (Current == '\n' && !IsAtEnd)
        {
            _position++;
            SkipSpaces();
        }
    }

    private void SkipSeparators()
    {
        SkipLineEnds();
        while (Current == ';')
        {
            _position++;
            SkipLineEnds();
        }
    }

    private ShellSyntaxException Unexpected() => IsAtEnd ? Incomplete("The command is not finished.") : Error($"'{Current}' is not expected here.");

    private ShellSyntaxException Error(string message) => new(message, CurrentLine(), isIncomplete: false);

    private ShellSyntaxException Incomplete(string message) => new(message, CurrentLine(), isIncomplete: true);

    private int CurrentLine() => 1 + _text.AsSpan(0, Math.Min(_position, _text.Length)).Count('\n');
}
