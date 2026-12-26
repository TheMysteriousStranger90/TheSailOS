namespace TheSailOS.Core.Applications.Sheets;

/// <summary>Calculates formulas. The cells they need have their values already.</summary>
/// <param name="getValue">The value of a cell.</param>
/// <param name="getValues">The values of all cells in a range that are not empty, row by row.</param>
internal sealed class FormulaEvaluator(Func<CellAddress, SheetValue> getValue, Func<CellRange, IEnumerable<SheetValue>> getValues)
{
    /// <summary>The longer ones first, because they begin like the others.</summary>
    private static readonly string[] s_comparisons = ["<=", ">=", "<>", "<", ">", "="];

    /// <summary>The names of all functions, for the help.</summary>
    public static IReadOnlyList<string> Functions { get; } =
    [
        "SUM", "AVERAGE", "MIN", "MAX", "COUNT", "COUNTA", "PRODUCT", "MEDIAN", "IF", "AND", "OR", "NOT", "ROUND", "INT", "ABS", "SQRT",
        "POWER", "MOD", "EXP", "LN", "LOG", "SIN", "COS", "TAN", "PI", "LEN", "UPPER", "LOWER", "TRIM", "LEFT", "RIGHT", "CONCAT", "COUNTIF", "SUMIF",
    ];

    public SheetValue Evaluate(FormulaNode node)
    {
        switch (node)
        {
            case FormulaNode.Constant constant:
                return constant.Value;
            case FormulaNode.Cell cell:
                return getValue(cell.Address);
            case FormulaNode.Negation negation:
                return Calculate(Evaluate(negation.Operand), static number => -number);
            case FormulaNode.Percent percent:
                return Calculate(Evaluate(percent.Operand), static number => number / 100);
            case FormulaNode.Chain chain:
                SheetValue result = Evaluate(chain.First);
                foreach ((string sign, FormulaNode operand) in chain.Rest)
                {
                    result = Combine(sign, result, Evaluate(operand));
                }

                return result;
            case FormulaNode.Call call:
                return Call(call.Function, call.Arguments);
            default:
                // A range where one value is needed.
                return SheetValue.Of(SheetError.Value);
        }
    }

    private static SheetValue Calculate(SheetValue value, Func<double, double> calculate) =>
        value.IsError ? value
        : value.TryGetNumber(out double number) ? SheetValue.Of(calculate(number))
        : SheetValue.Of(SheetError.Value);

    private static SheetValue Calculate(SheetValue left, SheetValue right, Func<double, double, double> calculate) =>
        left.IsError ? left
        : right.IsError ? right
        : left.TryGetNumber(out double first) && right.TryGetNumber(out double second) ? SheetValue.Of(calculate(first, second))
        : SheetValue.Of(SheetError.Value);

    private static SheetValue Combine(string sign, SheetValue left, SheetValue right)
    {
        if (left.IsError || right.IsError)
        {
            return left.IsError ? left : right;
        }

        return sign switch
        {
            "+" => Calculate(left, right, static (first, second) => first + second),
            "-" => Calculate(left, right, static (first, second) => first - second),
            "*" => Calculate(left, right, static (first, second) => first * second),
            "/" => Divide(left, right, static (first, second) => first / second),
            "^" => Calculate(left, right, Math.Pow),
            "&" => SheetValue.Of(left.Text + right.Text),
            "=" => SheetValue.Of(Compare(left, right) == 0),
            "<>" => SheetValue.Of(Compare(left, right) != 0),
            "<" => SheetValue.Of(Compare(left, right) < 0),
            ">" => SheetValue.Of(Compare(left, right) > 0),
            "<=" => SheetValue.Of(Compare(left, right) <= 0),
            _ => SheetValue.Of(Compare(left, right) >= 0),
        };
    }

    private static SheetValue Divide(SheetValue left, SheetValue right, Func<double, double, double> divide) =>
        !right.IsError && right.TryGetNumber(out double divisor) && divisor == 0
            ? left.IsError ? left : SheetValue.Of(SheetError.DivisionByZero)
            : Calculate(left, right, divide);

    /// <summary>Numbers come before texts. Upper and lower case are the same.</summary>
    private static int Compare(SheetValue left, SheetValue right)
    {
        // An empty cell is equal to 0 and to an empty text.
        bool isLeftText = left.Kind == SheetValueKind.Text || (left.Kind == SheetValueKind.Empty && right.Kind == SheetValueKind.Text);
        bool isRightText = right.Kind == SheetValueKind.Text || (right.Kind == SheetValueKind.Empty && left.Kind == SheetValueKind.Text);
        return isLeftText && isRightText ? string.Compare(left.Text, right.Text, StringComparison.OrdinalIgnoreCase)
            : isLeftText ? 1
            : isRightText ? -1
            : left.Number.CompareTo(right.Number);
    }

    private SheetValue Call(string function, IReadOnlyList<FormulaNode> arguments)
    {
        switch (function, arguments.Count)
        {
            case ("IF", 2 or 3):
                SheetValue condition = Evaluate(arguments[0]);
                return condition.IsError ? condition
                    : !condition.TryGetNumber(out double isTrue) ? SheetValue.Of(SheetError.Value)
                    : isTrue != 0 ? Evaluate(arguments[1])
                    : arguments.Count == 3 ? Evaluate(arguments[2])
                    : SheetValue.Of(false);
            case ("PI", 0):
                return SheetValue.Of(Math.PI);
            case ("NOT", 1):
                return Evaluate(arguments[0]) is var value && value.IsError ? value
                    : value.TryGetNumber(out double number) ? SheetValue.Of(number == 0)
                    : SheetValue.Of(SheetError.Value);
            case ("ROUND", 1 or 2):
                return Calculate(Evaluate(arguments[0]), arguments.Count == 2 ? Evaluate(arguments[1]) : SheetValue.Of(0.0), Round);
            case ("LOG", 1):
                return Calculate(Evaluate(arguments[0]), Math.Log10);
            case ("LOG", 2):
                return Calculate(Evaluate(arguments[0]), Evaluate(arguments[1]), Math.Log);
            case ("POWER", 2):
                return Calculate(Evaluate(arguments[0]), Evaluate(arguments[1]), Math.Pow);
            case ("MOD", 2):
                // The sign follows the divisor, as in other spreadsheets.
                return Divide(Evaluate(arguments[0]), Evaluate(arguments[1]), static (first, second) => first - (second * Math.Floor(first / second)));
            case ("LEFT" or "RIGHT", 1 or 2):
                return Cut(function, Evaluate(arguments[0]), arguments.Count == 2 ? Evaluate(arguments[1]) : SheetValue.Of(1));
            case ("COUNTIF", 2):
            case ("SUMIF", 2):
                return CallWithCondition(function, arguments[0], Evaluate(arguments[1]));
            case ("LEN" or "UPPER" or "LOWER" or "TRIM", 1):
                SheetValue text = Evaluate(arguments[0]);
                return text.IsError ? text : function switch
                {
                    "LEN" => SheetValue.Of(text.Text.Length),
                    "UPPER" => SheetValue.Of(text.Text.ToUpperInvariant()),
                    "LOWER" => SheetValue.Of(text.Text.ToLowerInvariant()),
                    _ => SheetValue.Of(text.Text.Trim()),
                };
        }

        Func<double, double>? simple = function switch
        {
            "ABS" => Math.Abs,
            "SQRT" => Math.Sqrt,
            "INT" => Math.Floor,
            "EXP" => Math.Exp,
            "LN" => Math.Log,
            "SIN" => Math.Sin,
            "COS" => Math.Cos,
            "TAN" => Math.Tan,
            _ => null,
        };
        return simple is not null && arguments.Count == 1 ? Calculate(Evaluate(arguments[0]), simple)
            : simple is null && Functions.Contains(function) && arguments.Count > 0 ? CallWithMany(function, arguments)
            : SheetValue.Of(Functions.Contains(function) ? SheetError.Syntax : SheetError.Name);
    }

    private static double Round(double number, double digits)
    {
        // Math.Round knows no negative digits, which round to tens and hundreds.
        double factor = Math.Pow(10, Math.Clamp(Math.Truncate(digits), -15, 15));
        double scaled = Math.Round(number * factor, MidpointRounding.AwayFromZero);
        return double.IsFinite(scaled) ? scaled / factor : number;
    }

    private static SheetValue Cut(string function, SheetValue text, SheetValue length)
    {
        if (text.IsError || length.IsError)
        {
            return text.IsError ? text : length;
        }

        if (!length.TryGetNumber(out double number) || number < 0)
        {
            return SheetValue.Of(SheetError.Value);
        }

        int count = (int)Math.Min(number, text.Text.Length);
        return SheetValue.Of(function == "LEFT" ? text.Text[..count] : text.Text[^count..]);
    }

    private IEnumerable<SheetValue> GetValues(FormulaNode argument) =>
        argument is FormulaNode.Range range ? getValues(range.Cells) : [Evaluate(argument)];

    /// <summary>A condition is a value, or a text such as <c>&gt;=10</c>.</summary>
    private SheetValue CallWithCondition(string function, FormulaNode cells, SheetValue condition)
    {
        if (condition.IsError)
        {
            return condition;
        }

        string text = condition.Text;
        string sign = s_comparisons.FirstOrDefault(sign => text.StartsWith(sign, StringComparison.Ordinal)) ?? "";
        SheetValue wanted = condition.Kind == SheetValueKind.Text ? SheetValue.Parse(text[sign.Length..]) : condition;
        SheetValue[] found =
        [
            .. GetValues(cells).Where(value => !value.IsError
                && (value.Kind == SheetValueKind.Text) == (wanted.Kind == SheetValueKind.Text)
                && Combine(sign.Length == 0 ? "=" : sign, value, wanted).Number != 0),
        ];
        return SheetValue.Of(function == "COUNTIF" ? found.Length : found.Sum(value => value.Number));
    }

    /// <summary>Functions over any number of cells. Texts in a range are left out, as headings usually are.</summary>
    private SheetValue CallWithMany(string function, IReadOnlyList<FormulaNode> arguments)
    {
        SheetValue[] values = [.. arguments.SelectMany(GetValues)];
        if (function == "COUNTA")
        {
            return SheetValue.Of(values.Count(value => value.Kind != SheetValueKind.Empty));
        }

        if (function != "COUNT" && Array.Find(values, value => value.IsError) is { IsError: true } error)
        {
            return error;
        }

        if (function == "CONCAT")
        {
            return SheetValue.Of(string.Concat(values.Select(value => value.Text)));
        }

        double[] numbers = [.. values.Where(value => value.Kind is SheetValueKind.Number or SheetValueKind.Logical).Select(value => value.Number)];
        return function switch
        {
            "SUM" => SheetValue.Of(numbers.Sum()),
            "COUNT" => SheetValue.Of(numbers.Length),
            "PRODUCT" => SheetValue.Of(numbers.Aggregate(1.0, static (product, number) => product * number)),
            "AND" => SheetValue.Of(numbers.All(number => number != 0)),
            "OR" => SheetValue.Of(numbers.Any(number => number != 0)),
            "MIN" => SheetValue.Of(numbers.DefaultIfEmpty().Min()),
            "MAX" => SheetValue.Of(numbers.DefaultIfEmpty().Max()),
            "MEDIAN" when numbers.Length > 0 => SheetValue.Of(GetMedian(numbers)),
            "AVERAGE" when numbers.Length > 0 => SheetValue.Of(numbers.Average()),
            "AVERAGE" or "MEDIAN" => SheetValue.Of(SheetError.DivisionByZero),
            _ => SheetValue.Of(SheetError.Syntax),
        };
    }

    private static double GetMedian(double[] numbers)
    {
        Array.Sort(numbers);
        int middle = numbers.Length / 2;
        return numbers.Length % 2 == 1 ? numbers[middle] : (numbers[middle - 1] + numbers[middle]) / 2;
    }
}
