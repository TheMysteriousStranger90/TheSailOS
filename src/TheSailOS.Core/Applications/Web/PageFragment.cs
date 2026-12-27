namespace TheSailOS.Core.Applications.Web;

/// <summary>Something that is drawn: a piece of a line, a picture, or a coloured box.</summary>
public sealed class PageFragment
{
    public double X { get; internal set; }

    public double Y { get; internal set; }

    public double Width { get; internal set; }

    public double Height { get; internal set; }

    /// <summary>The text, or for a picture what stands in its place.</summary>
    public string? Text { get; init; }

    public TextStyle? Style { get; init; }

    /// <summary>Where the letters stand, counted from <see cref="Y"/>.</summary>
    public double Baseline { get; init; }

    /// <summary>The address of the picture as it stands in the page.</summary>
    public string? Picture { get; init; }

    /// <summary>A field or a button of a form, or <see langword="null"/>. For a button <see cref="Text"/> is what stands on it.</summary>
    public PageControl? Control { get; init; }

    /// <summary>The element it belongs to. It may have left the page since.</summary>
    public HtmlNode? Source { get; init; }

    /// <summary>The colour of the line around a button.</summary>
    public uint BorderColor { get; init; }

    /// <summary>The colour that fills a box.</summary>
    public uint Color { get; init; }

    /// <summary>Which link of the page it belongs to, or -1.</summary>
    public int Link { get; init; } = -1;

    /// <summary>Whether a new line or block begins here, for searching and copying.</summary>
    public bool BeginsLine { get; init; }

    public bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
}
