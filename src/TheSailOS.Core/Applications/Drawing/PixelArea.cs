namespace TheSailOS.Core.Applications.Drawing;

/// <summary>A rectangle of pixels. The right column and the bottom row do not belong to it.</summary>
public readonly record struct PixelArea(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);

    public int Height => Math.Max(0, Bottom - Top);

    public bool IsEmpty => Width == 0 || Height == 0;

    /// <summary>The smallest area with both in it.</summary>
    public PixelArea Union(PixelArea other) =>
        IsEmpty ? other
        : other.IsEmpty ? this
        : new PixelArea(Math.Min(Left, other.Left), Math.Min(Top, other.Top), Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));

    /// <returns>The part that is in both, or an empty area at the corner.</returns>
    public PixelArea Intersect(PixelArea other)
    {
        var common = new PixelArea(Math.Max(Left, other.Left), Math.Max(Top, other.Top), Math.Min(Right, other.Right), Math.Min(Bottom, other.Bottom));
        return common.IsEmpty ? default : common;
    }
}
