using System.Text;

namespace TheSailOS.Core.Lua;

/// <summary>
/// The patterns of Lua, such as <c>(%a+)=(%d*)</c>. The engine has them too, but there one line can search for hours and
/// nothing stops it. Here every step is counted. A text of Lua has one character for each byte.
/// </summary>
internal sealed class LuaPattern(string text, string pattern, Action check)
{
    public const int MaximumCaptures = 32;
    private const int MaximumDepth = 100;
    private const int StepsForCheck = 2048;
    private const char Escape = '%';

    /// <summary>In place of a length: the capture is still open, or it is only a position.</summary>
    private const int Open = -1;
    private const int Position = -2;

    private readonly (int Start, int Length)[] _captures = new (int, int)[MaximumCaptures];
    private int _steps;
    private int _depth;

    /// <summary>How many parts of the pattern stand in brackets.</summary>
    public int Count { get; private set; }

    /// <param name="start">Where in the text to look.</param>
    /// <param name="from">Where the pattern begins: behind a <c>^</c>.</param>
    /// <returns>The end of what fits there, or -1.</returns>
    /// <exception cref="LuaFailedException">The pattern makes no sense.</exception>
    public int Match(int start, int from)
    {
        Count = 0;
        _depth = 0;
        return Run(start, from);
    }

    /// <summary>A capture, or the whole match if the pattern has none.</summary>
    /// <param name="index">Its number, from 0.</param>
    /// <param name="start">Where the match begins.</param>
    /// <param name="end">Where it ends.</param>
    /// <returns>The text, or its place counted from 1.</returns>
    public (string? Text, int Place) Get(int index, int start, int end)
    {
        if (index >= Count)
        {
            return index == 0 ? (text[start..end], 0) : throw new LuaFailedException($"invalid capture index %{index + 1}");
        }

        (int from, int length) = _captures[index];
        return length switch
        {
            Position => (null, from + 1),
            Open => throw new LuaFailedException("unfinished capture"),
            _ => (text.Substring(from, length), 0),
        };
    }

    /// <summary>What stands for a match in the new text: <c>%0</c> is all of it, <c>%1</c> the first capture.</summary>
    public void Expand(string replacement, int start, int end, StringBuilder result)
    {
        for (int i = 0; i < replacement.Length; i++)
        {
            if (replacement[i] != Escape)
            {
                result.Append(replacement[i]);
                continue;
            }

            char next = ++i < replacement.Length ? replacement[i] : '\0';
            if (next == Escape)
            {
                result.Append(Escape);
            }
            else if (next == '0')
            {
                result.Append(text, start, end - start);
            }
            else if (char.IsAsciiDigit(next))
            {
                (string? capture, int place) = Get(next - '1', start, end);
                result.Append(capture ?? place.ToString(global::System.Globalization.CultureInfo.InvariantCulture));
            }
            else
            {
                throw new LuaFailedException("invalid use of '%' in replacement string");
            }
        }
    }

    private int Run(int at, int from)
    {
        if (++_depth > MaximumDepth)
        {
            throw new LuaFailedException("pattern too complex");
        }

        try
        {
            while (true)
            {
                Step();
                if (from == pattern.Length)
                {
                    return at;
                }

                switch (pattern[from])
                {
                    case '(':
                        bool isPosition = from + 1 < pattern.Length && pattern[from + 1] == ')';
                        return StartCapture(at, from + (isPosition ? 2 : 1), isPosition ? Position : Open);
                    case ')':
                        return EndCapture(at, from + 1);
                    case '$' when from + 1 == pattern.Length:
                        return at == text.Length ? at : -1;
                    case Escape when from + 1 < pattern.Length && pattern[from + 1] == 'b':
                        at = MatchBalance(at, from + 2);
                        if (at < 0)
                        {
                            return -1;
                        }

                        from += 4;
                        continue;
                    case Escape when from + 1 < pattern.Length && pattern[from + 1] == 'f':
                        from += 2;
                        if (from >= pattern.Length || pattern[from] != '[')
                        {
                            throw new LuaFailedException("missing '[' after '%f' in pattern");
                        }

                        int afterSet = FindEnd(from);
                        if (IsInSet(at == 0 ? '\0' : text[at - 1], from, afterSet - 1) || !IsInSet(at < text.Length ? text[at] : '\0', from, afterSet - 1))
                        {
                            return -1;
                        }

                        from = afterSet;
                        continue;
                    case Escape when from + 1 < pattern.Length && char.IsAsciiDigit(pattern[from + 1]):
                        at = MatchCapture(at, pattern[from + 1]);
                        if (at < 0)
                        {
                            return -1;
                        }

                        from += 2;
                        continue;
                }

                int end = FindEnd(from);
                char repeat = end < pattern.Length ? pattern[end] : '\0';
                switch (repeat)
                {
                    case '?':
                        if (IsMatch(at, from, end) && Run(at + 1, end + 1) is >= 0 and var with)
                        {
                            return with;
                        }

                        from = end + 1;
                        continue;
                    case '+':
                        return IsMatch(at, from, end) ? Expand(at + 1, from, end) : -1;
                    case '*':
                        return Expand(at, from, end);
                    case '-':
                        while (true)
                        {
                            if (Run(at, end + 1) is >= 0 and var least)
                            {
                                return least;
                            }

                            if (!IsMatch(at, from, end))
                            {
                                return -1;
                            }

                            at++;
                            Step();
                        }

                    default:
                        if (!IsMatch(at, from, end))
                        {
                            return -1;
                        }

                        at++;
                        from = end;
                        continue;
                }
            }
        }
        finally
        {
            _depth--;
        }
    }

    private void Step()
    {
        if (++_steps % StepsForCheck == 0)
        {
            check();
        }
    }

    /// <summary>As many as possible, and fewer if the rest does not fit then.</summary>
    private int Expand(int at, int from, int end)
    {
        int count = 0;
        while (IsMatch(at + count, from, end))
        {
            count++;
            Step();
        }

        for (; count >= 0; count--)
        {
            Step();
            if (Run(at + count, end + 1) is >= 0 and var found)
            {
                return found;
            }
        }

        return -1;
    }

    private int StartCapture(int at, int from, int kind)
    {
        if (Count >= MaximumCaptures)
        {
            throw new LuaFailedException("too many captures");
        }

        _captures[Count++] = (at, kind);
        int result = Run(at, from);
        if (result < 0)
        {
            Count--;
        }

        return result;
    }

    private int EndCapture(int at, int from)
    {
        int open = Count - 1;
        while (open >= 0 && _captures[open].Length != Open)
        {
            open--;
        }

        if (open < 0)
        {
            throw new LuaFailedException("invalid pattern capture");
        }

        _captures[open].Length = at - _captures[open].Start;
        int result = Run(at, from);
        if (result < 0)
        {
            _captures[open].Length = Open;
        }

        return result;
    }

    private int MatchBalance(int at, int from)
    {
        if (from + 1 >= pattern.Length)
        {
            throw new LuaFailedException("missing arguments to '%b' in pattern");
        }

        if (at >= text.Length || text[at] != pattern[from])
        {
            return -1;
        }

        int depth = 1;
        for (int i = at + 1; i < text.Length; i++)
        {
            Step();
            if (text[i] == pattern[from + 1])
            {
                if (--depth == 0)
                {
                    return i + 1;
                }
            }
            else if (text[i] == pattern[from])
            {
                depth++;
            }
        }

        return -1;
    }

    private int MatchCapture(int at, char digit)
    {
        int index = digit - '1';
        if (index < 0 || index >= Count || _captures[index].Length == Open)
        {
            throw new LuaFailedException($"invalid capture index %{digit}");
        }

        (int start, int length) = _captures[index];
        return length >= 0 && string.CompareOrdinal(text, start, text, at, length) == 0 && at + length <= text.Length ? at + length : -1;
    }

    /// <summary>Behind one character, class or set of the pattern.</summary>
    private int FindEnd(int from)
    {
        char first = pattern[from++];
        if (first == Escape)
        {
            return from < pattern.Length ? from + 1 : throw new LuaFailedException("malformed pattern (ends with '%')");
        }

        if (first != '[')
        {
            return from;
        }

        if (from < pattern.Length && pattern[from] == '^')
        {
            from++;
        }

        // A bracket right at the beginning belongs to the set.
        do
        {
            if (from >= pattern.Length)
            {
                throw new LuaFailedException("malformed pattern (missing ']')");
            }

            if (pattern[from++] == Escape)
            {
                from++;
            }
        }
        while (from >= pattern.Length || pattern[from] != ']');

        return from + 1;
    }

    private bool IsMatch(int at, int from, int end) => at < text.Length && pattern[from] switch
    {
        '.' => true,
        Escape => IsInClass(text[at], pattern[from + 1]),
        '[' => IsInSet(text[at], from, end - 1),
        var letter => letter == text[at],
    };

    /// <param name="letter">What to look for.</param>
    /// <param name="from">The bracket that opens the set.</param>
    /// <param name="end">The bracket that closes it.</param>
    private bool IsInSet(char letter, int from, int end)
    {
        bool isWanted = true;
        if (pattern[from + 1] == '^')
        {
            isWanted = false;
            from++;
        }

        while (++from < end)
        {
            if (pattern[from] == Escape)
            {
                from++;
                if (IsInClass(letter, pattern[from]))
                {
                    return isWanted;
                }
            }
            else if (from + 2 < end && pattern[from + 1] == '-')
            {
                if (letter >= pattern[from] && letter <= pattern[from + 2])
                {
                    return isWanted;
                }

                from += 2;
            }
            else if (pattern[from] == letter)
            {
                return isWanted;
            }
        }

        return !isWanted;
    }

    private static bool IsInClass(char letter, char name)
    {
        bool result;
        switch (char.ToLowerInvariant(name))
        {
            case 'a':
                result = char.IsAsciiLetter(letter);
                break;
            case 'c':
                result = letter is < ' ' or '\x7F';
                break;
            case 'd':
                result = char.IsAsciiDigit(letter);
                break;
            case 'g':
                result = letter is > ' ' and < '\x7F';
                break;
            case 'l':
                result = char.IsAsciiLetterLower(letter);
                break;
            case 'p':
                result = letter is > ' ' and < '\x7F' && !char.IsAsciiLetterOrDigit(letter);
                break;
            case 's':
                result = letter is ' ' or (>= '\t' and <= '\r');
                break;
            case 'u':
                result = char.IsAsciiLetterUpper(letter);
                break;
            case 'w':
                result = char.IsAsciiLetterOrDigit(letter);
                break;
            case 'x':
                result = char.IsAsciiHexDigit(letter);
                break;
            default:
                return name == letter;
        }

        return char.IsAsciiLetterUpper(name) ? !result : result;
    }
}
