using Avalonia;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal static class PixelRectExtensions
{
    /// <summary>One pixel more on every side, for shapes that end in the middle of a pixel.</summary>
    public static PixelRect Inflated(this PixelRect rect) => new(rect.X - 1, rect.Y - 1, rect.Width + 2, rect.Height + 2);
}
