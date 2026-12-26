namespace TheSailOS.Core.Applications.Web;

/// <summary>How an element looks, after all rules. Lengths are pixels, except those that depend on the space around it.</summary>
public sealed record PageStyle(TextStyle Text)
{
    public PageDisplay Display { get; init; }

    public PageAlignment Alignment { get; init; }

    /// <summary>The height of a line in relation to the font.</summary>
    public double LineHeight { get; init; } = 1.4;

    /// <summary>Whether spaces and line breaks stay as they are.</summary>
    public bool KeepsSpaces { get; init; }

    public bool IsUpperCase { get; init; }

    public bool IsHidden { get; init; }

    /// <summary>What stands before the items of a list: <c>disc</c>, <c>decimal</c>, <c>none</c>...</summary>
    public string Marker { get; init; } = "disc";

    /// <summary>The colour behind it, not inherited.</summary>
    public uint Background { get; init; }

    public PageEdges Margin { get; init; }

    public PageEdges Padding { get; init; }

    public PageEdges Border { get; init; }

    public uint BorderColor { get; init; }

    public CssLength? Width { get; init; }

    public CssLength? MaximumWidth { get; init; }

    public CssLength? Height { get; init; }

    /// <summary>Whether the space at both sides is the same.</summary>
    public bool IsCentered { get; init; }

    /// <summary>Where the contents of a cell stand if the row is higher.</summary>
    public PageAlignment VerticalAlignment { get; init; }
}
