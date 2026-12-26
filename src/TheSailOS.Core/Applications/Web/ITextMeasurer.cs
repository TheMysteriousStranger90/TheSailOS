namespace TheSailOS.Core.Applications.Web;

/// <summary>Knows the fonts. Called from any thread.</summary>
public interface ITextMeasurer
{
    /// <summary>The width of a text on one line. A part of a text is as wide as the same text alone.</summary>
    double Measure(ReadOnlySpan<char> text, TextStyle style);

    /// <summary>How far the letters reach above the line they stand on.</summary>
    double GetAscent(TextStyle style);

    /// <summary>How far they reach below it.</summary>
    double GetDescent(TextStyle style);
}
