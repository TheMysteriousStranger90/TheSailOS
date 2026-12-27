using System.Runtime.InteropServices;
using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <summary>The picture of the mouse pointer.</summary>
/// <param name="Image">Premultiplied pixels.</param>
/// <param name="HotSpotX">The column that points.</param>
/// <param name="HotSpotY">The row that points.</param>
public sealed record PointerShape(PixelBuffer Image, int HotSpotX, int HotSpotY)
{
    /// <summary>What the pointer covers when it points at a place. It may reach out of the screen.</summary>
    public PixelRect GetArea(int x, int y) => new(x - HotSpotX, y - HotSpotY, Image.Width, Image.Height);

    /// <summary>Draws the pointer over a frame into a screen of the same size, which needs not show the frame there yet.</summary>
    /// <param name="frame">What lies under the pointer.</param>
    /// <param name="screen">Where the result goes.</param>
    /// <param name="x">The column it points at.</param>
    /// <param name="y">The row it points at.</param>
    public void DrawOver(PixelBuffer frame, Span<int> screen, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(frame);

        PixelRect area = GetArea(x, y);
        PixelRect visible = area.Intersect(new PixelRect(0, 0, frame.Width, frame.Height));
        for (int row = visible.Y; row < visible.Bottom; row++)
        {
            ReadOnlySpan<uint> source = MemoryMarshal.Cast<int, uint>(Image.Row(row - area.Y));
            Span<int> below = frame.Row(row);
            Span<int> target = screen.Slice(row * frame.Width, frame.Width);
            for (int column = visible.X; column < visible.Right; column++)
            {
                target[column] = (int)PixelMath.Over((uint)below[column], source[column - area.X]);
            }
        }
    }
}
