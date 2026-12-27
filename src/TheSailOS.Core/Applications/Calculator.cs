using System.Globalization;

namespace TheSailOS.Core.Applications;

/// <summary>Evaluates expressions such as <c>2 * (3 + 4) ^ 2</c> or <c>sqrt(2) * pi</c>.</summary>
public sealed class Calculator
{
    /// <summary>Limits the recursion: a stack of the kernel has no guard at its end.</summary>
    private const int MaximumDepth = 50;

    private static readonly Dictionary<string, Func<double, double>> s_functions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = Math.Sqrt,
        ["abs"] = Math.Abs,
        ["round"] = Math.Round,
        ["sin"] = Math.Sin,
        ["cos"] = Math.Cos,
        ["tan"] = Math.Tan,
        ["ln"] = Math.Log,
        ["log"] = Math.Log10,
    };

    private readonly string _text;
    private int _position;
    private int _depth;

    private Calculator(string text) => _text = text;

    /// <exception cref="FormatException">The expression is not valid or has no result.</exception>
    public static double Evaluate(string expression)
    {
        ArgumentNullException.ThrowIfNull(expression);

        var calculator = new Calculator(expression);
        double result = calculator.ParseSum();
        return calculator.Peek() != '\0' ? throw calculator.Unexpected()
            : double.IsFinite(result) ? result
            : throw new FormatException("There is no result.");
    }

    public static string Format(double value) => value.ToString("G15", CultureInfo.InvariantCulture);

    private double ParseSum()
    {
        if (++_depth > MaximumDepth)
        {
            throw new FormatException("The expression is nested too deeply.");
        }

        double value = ParseProduct();
        while (Peek() is '+' or '-')
        {
            value = _text[_position++] == '+' ? value + ParseProduct() : value - ParseProduct();
        }

        _depth--;
        return value;
    }

    private double ParseProduct()
    {
        double value = ParseSign();
        while (Peek() is '*' or '/' or '%')
        {
            char sign = _text[_position++];
            double right = ParseSign();
            value = sign == '*' ? value * right
                : right == 0 ? throw new FormatException("Division by zero.")
                : sign == '/' ? value / right
                : value % right;
        }

        return value;
    }

    private double ParseSign()
    {
        bool isNegative = false;
        while (Peek() is '-' or '+')
        {
            isNegative ^= _text[_position++] == '-';
        }

        double value = ParsePower();
        return isNegative ? -value : value;
    }

    /// <summary>2 ^ 3 ^ 2 is 2 ^ 9, and -2 ^ 2 is -4, as in mathematics.</summary>
    private double ParsePower()
    {
        double value = ParseOperand();
        if (Peek() != '^')
        {
            return value;
        }

        _position++;
        if (++_depth > MaximumDepth)
        {
            throw new FormatException("The expression is nested too deeply.");
        }

        double result = Math.Pow(value, ParseSign());
        _depth--;
        return result;
    }

    private double ParseOperand()
    {
        char next = Peek();
        if (next == '(')
        {
            _position++;
            double value = ParseSum();
            return Peek() == ')' && _position++ >= 0 ? value : throw new FormatException("A closing ) is missing.");
        }

        int start = _position;
        if (char.IsAsciiLetter(next))
        {
            while (_position < _text.Length && char.IsAsciiLetter(_text[_position]))
            {
                _position++;
            }

            string name = _text[start.._position];
            return name.Equals("pi", StringComparison.OrdinalIgnoreCase) ? Math.PI
                : name.Equals("e", StringComparison.OrdinalIgnoreCase) ? Math.E
                : s_functions.TryGetValue(name, out Func<double, double>? function) && Peek() == '(' ? function(ParseOperand())
                : throw new FormatException($"'{name}' is unknown.");
        }

        while (_position < _text.Length && (char.IsAsciiDigit(_text[_position]) || _text[_position] == '.'))
        {
            _position++;
        }

        return double.TryParse(_text.AsSpan(start, _position - start), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)
            ? number
            : throw Unexpected();
    }

    /// <summary>The next character that is not a space, or 0 at the end.</summary>
    private char Peek()
    {
        while (_position < _text.Length && char.IsWhiteSpace(_text[_position]))
        {
            _position++;
        }

        return _position < _text.Length ? _text[_position] : '\0';
    }

    private FormatException Unexpected() =>
        new(_position < _text.Length ? $"'{_text[_position]}' is not expected here." : "The expression is not finished.");
}
