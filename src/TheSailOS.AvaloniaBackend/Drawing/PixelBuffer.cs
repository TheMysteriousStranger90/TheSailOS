namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>An image in memory: one <see cref="int"/> per pixel, 0xAARRGGBB with premultiplied alpha.</summary>
public sealed class PixelBuffer
{
    public PixelBuffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);

        Width = width;
        Height = height;
        Pixels = new int[width * height];
    }

    /// <summary>Uses an array that is at least as large as the image.</summary>
    internal PixelBuffer(int width, int height, int[] pixels)
    {
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The pixels, row by row without padding.</summary>
#pragma warning disable CA1819 // Shared on purpose: the display copies whole rows out of it on every frame.
    public int[] Pixels { get; }
#pragma warning restore CA1819

    public Span<int> Row(int y) => Pixels.AsSpan(y * Width, Width);
}
