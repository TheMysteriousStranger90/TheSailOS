namespace TheSailOS.Core.Applications.Web;

/// <summary>What a piece of text looks like.</summary>
/// <param name="Size">The size of the font in pixels.</param>
/// <param name="Color">The colour as 0xAARRGGBB.</param>
public sealed record TextStyle(double Size, uint Color)
{
    public bool IsBold { get; init; }

    public bool IsItalic { get; init; }

    public bool IsMonospace { get; init; }

    public bool IsUnderlined { get; init; }

    public bool IsStruck { get; init; }

    /// <summary>How far it is above the line, for small numbers.</summary>
    public double Raise { get; init; }
}
