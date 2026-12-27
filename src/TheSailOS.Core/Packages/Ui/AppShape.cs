namespace TheSailOS.Core.Packages.Ui;

/// <summary>Something drawn on a canvas. What the numbers mean depends on the kind.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="X">The left edge, the middle of a circle, or the beginning of a line.</param>
/// <param name="Y">The upper edge, the middle of a circle, or the beginning of a line.</param>
/// <param name="Width">The width, the radius of a circle, the end of a line, or the size of letters.</param>
/// <param name="Height">The height, or the end of a line.</param>
/// <param name="Color">As in <see cref="AppElement.Color"/>.</param>
public readonly record struct AppShape(AppShapeKind Kind, double X, double Y, double Width, double Height, string Color)
{
    public string Text { get; init; } = "";

    public double Thickness { get; init; } = 1;
}
