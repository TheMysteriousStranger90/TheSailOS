using System.Globalization;

namespace TheSailOS.Core.Shell.Execution;

/// <summary>Evaluates <c>$((...))</c> with whole numbers. Comparisons give 1 or 0; unknown variables are 0.</summary>
internal sealed class Arithmetic
{
    private const int MaximumDepth = 40;

    private static readonly string[][] s_levels =
    [
        ["||"],
        ["&&"],
        ["==", "!="],
        ["<=", ">=", "<", ">"],
        ["+", "-"],
        ["*", "/", "%"],
    ];

    private readonly string _text;
    private readonly Func<string, string> _getVariable;
    private int _position;
    private int _depth;

    private Arithmetic(string text, Func<string, string> getVariable)
    {
        _text = text;
        _getVariable = getVariable;
    }

    /// <exception cref="ShellException">The expression is not valid.</exception>
    public static long Evaluate(string text, Func<string, string> getVariable)
    {
        var arithmetic = new Arithmetic(text, getVariable);
        try
        {
            long value = arithmetic.ParseLevel(0);
            arithmetic.SkipSpaces();
            return arithmetic._position == text.Length ? value : throw arithmetic.Invalid();
        }
        catch (DivideByZeroException)
        {
            throw new ShellException($"Division by zero in '{text.Trim()}'.");
        }
        catch (OverflowException)
        {
            throw new ShellException($"The numbers in '{text.Trim()}' are too large.");
        }
    }

    private static long Apply(string sign, long left, long right) => sign switch
    {
        "||" => left != 0 || right != 0 ? 1 : 0,
        "&&" => left != 0 && right != 0 ? 1 : 0,
        "==" => left == right ? 1 : 0,
        "!=" => left != right ? 1 : 0,
        "<=" => left <= right ? 1 : 0,
        ">=" => left >= right ? 1 : 0,
        "<" => left < right ? 1 : 0,
        ">" => left > right ? 1 : 0,
        "+" => checked(left + right),
        "-" => checked(left - right),
        "*" => checked(left * right),
        "/" => checked(left / right),

        // The smallest number modulo -1 traps in the processor.
        _ => right == -1 ? 0 : left % right,
    };

    private long ParseLevel(int level)
    {
        if (level == s_levels.Length)
        {
            return ParseOperand();
        }

        long value = ParseLevel(level + 1);
        while (true)
        {
            SkipSpaces();
            string? sign = s_levels[level].FirstOrDefault(Matches);
            if (sign is null)
            {
                return value;
            }

            _position += sign.Length;
            value = Apply(sign, value, ParseLevel(level + 1));
        }
    }

    private long ParseOperand()
    {
        if (++_depth > MaximumDepth)
        {
            throw Invalid();
        }

        SkipSpaces();
        long value;
        if (Take('-'))
        {
            value = checked(-ParseOperand());
        }
        else if (Take('+'))
        {
            value = ParseOperand();
        }
        else if (Take('!'))
        {
            value = ParseOperand() == 0 ? 1 : 0;
        }
        else if (Take('('))
        {
            value = ParseLevel(0);
            SkipSpaces();
            if (!Take(')'))
            {
                throw Invalid();
            }
        }
        else
        {
            value = ParseNumberOrVariable();
        }

        _depth--;
        return value;
    }

    private long ParseNumberOrVariable()
    {
        Take('$');
        int start = _position;
        while (_position < _text.Length && (char.IsAsciiLetterOrDigit(_text[_position]) || _text[_position] is '_' or '#' or '?'))
        {
            _position++;
        }

        string name = _text[start.._position];
        if (name.Length == 0)
        {
            throw Invalid();
        }

        bool isVariable = !char.IsAsciiDigit(name[0]) || (start > 0 && _text[start - 1] == '$');
        string number = isVariable ? _getVariable(name) : name;
        return number.Length == 0 ? 0
            : long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value) ? value
            : throw new ShellException($"'{number}' is not a whole number.");
    }

    private bool Matches(string sign) => string.CompareOrdinal(_text, _position, sign, 0, sign.Length) == 0;

    private bool Take(char character)
    {
        if (_position >= _text.Length || _text[_position] != character)
        {
            return false;
        }

        _position++;
        return true;
    }

    private void SkipSpaces()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }
    }

    private ShellException Invalid() => new($"'{_text.Trim()}' is not a valid expression.");
}
