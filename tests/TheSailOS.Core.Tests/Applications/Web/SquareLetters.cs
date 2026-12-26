using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Core.Tests.Applications.Web;

/// <summary>A font whose letters are all half as wide as high.</summary>
internal sealed class SquareLetters : ITextMeasurer
{
    public double Measure(ReadOnlySpan<char> text, TextStyle style) => text.Length * style.Size / 2;

    public double GetAscent(TextStyle style) => style.Size * 0.8;

    public double GetDescent(TextStyle style) => style.Size * 0.2;
}
