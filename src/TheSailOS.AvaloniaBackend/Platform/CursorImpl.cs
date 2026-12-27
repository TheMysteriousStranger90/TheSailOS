using Avalonia;
using Avalonia.Input;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Platform;

/// <param name="Type">One of the standard shapes, or <see langword="null"/> for an own picture.</param>
/// <param name="Image">The own picture.</param>
/// <param name="HotSpot">The place in the picture that points.</param>
internal sealed record CursorImpl(StandardCursorType? Type, PixelBuffer? Image = null, PixelPoint HotSpot = default) : ICursorImpl
{
    public void Dispose()
    {
    }
}
