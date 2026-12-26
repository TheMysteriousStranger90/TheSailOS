using System.Globalization;

namespace TheSailOS.Core.Applications.Web;

/// <summary>A length, such as <c>1.5em</c>, <c>20px</c> or <c>50%</c>.</summary>
/// <param name="Value">The number.</param>
/// <param name="Unit">What it counts.</param>
public readonly record struct CssLength(double Value, CssUnit Unit)
{
    private const double Longest = 100_000;

    /// <returns><see langword="null"/> for <c>auto</c>, calculations and what makes no sense.</returns>
    public static CssLength? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        ReadOnlySpan<char> value = text.AsSpan().Trim();
        int end = value.Length;
        while (end > 0 && (char.IsAsciiLetter(value[end - 1]) || value[end - 1] == '%'))
        {
            end--;
        }

        if (!double.TryParse(value[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out double number) || !(Math.Abs(number) < Longest))
        {
            return null;
        }

        return value[end..] switch
        {
            "" => new CssLength(number, number == 0 ? CssUnit.Pixel : CssUnit.None),
            "px" => new CssLength(number, CssUnit.Pixel),
            "em" => new CssLength(number, CssUnit.Font),
            "rem" => new CssLength(number * 16, CssUnit.Pixel),
            "pt" => new CssLength(number * 4 / 3, CssUnit.Pixel),
            "ch" or "ex" => new CssLength(number / 2, CssUnit.Font),
            "%" or "vw" or "dvw" => new CssLength(number, CssUnit.Percent),
            _ => null,
        };
    }

    /// <param name="fontSize">What <c>1em</c> is.</param>
    /// <param name="whole">What <c>100%</c> is.</param>
    public double ToPixels(double fontSize, double whole) => Unit switch
    {
        CssUnit.Font => Value * fontSize,
        CssUnit.Percent => Value * whole / 100,
        _ => Value,
    };
}
