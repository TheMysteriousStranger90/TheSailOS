using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A pixel buffer and the device position of its first pixel: the target itself or a temporary layer.</summary>
internal sealed record Surface(PixelBuffer Buffer, int X, int Y)
{
    public PixelRect Bounds => new(X, Y, Buffer.Width, Buffer.Height);
}
