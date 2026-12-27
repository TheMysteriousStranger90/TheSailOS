using System.Globalization;

namespace TheSailOS.Core.Applications.Sheets;

/// <summary>What is in a cell, or what a formula gives.</summary>
public readonly record struct SheetValue
{
    private static readonly string[] s_errors = ["#SYNTAX", "#NAME", "#REF", "#VALUE", "#DIV/0", "#NUM", "#CYCLE"];

    private readonly string? _text;

    private SheetValue(SheetValueKind kind, double number = 0, string? text = null, SheetError error = default)
    {
        Kind = kind;
        Number = number;
        _text = text;
        Error = error;
    }

    public SheetValueKind Kind { get; }

    /// <summary>The number; 1 or 0 for a logical value.</summary>
    public double Number { get; }

    public SheetError Error { get; }

    public bool IsError => Kind == SheetValueKind.Error;

    /// <summary>What the cell shows.</summary>
    public string Text => Kind switch
    {
        SheetValueKind.Number => Number.ToString("G12", CultureInfo.InvariantCulture),
        SheetValueKind.Logical => Number != 0 ? "TRUE" : "FALSE",
        SheetValueKind.Error => s_errors[(int)Error],
        _ => _text ?? "",
    };

    public static SheetValue Of(double number) =>
        double.IsFinite(number) ? new SheetValue(SheetValueKind.Number, number) : Of(SheetError.Number);

    public static SheetValue Of(string text) => new(SheetValueKind.Text, text: text);

    public static SheetValue Of(bool value) => new(SheetValueKind.Logical, value ? 1 : 0);

    public static SheetValue Of(SheetError error) => new(SheetValueKind.Error, error: error);

    /// <summary>Understands what somebody types into a cell that is no formula.</summary>
    public static SheetValue Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        string trimmed = text.Trim();
        return trimmed.Length == 0 ? default
            : trimmed[0] == '\'' ? Of(trimmed[1..])
            : trimmed.Equals("true", StringComparison.OrdinalIgnoreCase) ? Of(true)
            : trimmed.Equals("false", StringComparison.OrdinalIgnoreCase) ? Of(false)
            : TryParseNumber(trimmed, out double number) ? Of(number)
            : Of(text);
    }

    /// <summary>Uses the value where a number is needed. An empty cell counts as 0.</summary>
    public bool TryGetNumber(out double number)
    {
        number = Number;
        return Kind is SheetValueKind.Empty or SheetValueKind.Number or SheetValueKind.Logical
            || (Kind == SheetValueKind.Text && TryParseNumber(Text.Trim(), out number));
    }

    /// <summary>A percent sign and a decimal comma are fine too; much of Europe writes 3,5.</summary>
    private static bool TryParseNumber(string text, out double number)
    {
        bool isPercent = text.EndsWith('%');
        string digits = isPercent ? text[..^1] : text;
        if (!digits.Contains('.', StringComparison.Ordinal))
        {
            digits = digits.Replace(',', '.');
        }

        if (!double.TryParse(digits, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out number)
            || !double.IsFinite(number))
        {
            number = 0;
            return false;
        }

        number = isPercent ? number / 100 : number;
        return true;
    }
}
