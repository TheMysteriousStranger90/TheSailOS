using System.Runtime.InteropServices;
using Avalonia;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>The pixels of a layer at the place where they were drawn, optionally moved.</summary>
internal sealed class BufferPaint(Surface surface, int offsetX = 0, int offsetY = 0) : Paint
{
    public override void GetRow(int x, int y, Span<uint> colors)
    {
        colors.Clear();
        PixelRect common = new PixelRect(x - offsetX, y - offsetY, colors.Length, 1).Intersect(surface.Bounds);
        if (common.Width > 0 && common.Height > 0)
        {
            MemoryMarshal.Cast<int, uint>(surface.Buffer.Row(common.Y - surface.Y)).Slice(common.X - surface.X, common.Width)
                .CopyTo(colors[(common.X - (x - offsetX))..]);
        }
    }
}
