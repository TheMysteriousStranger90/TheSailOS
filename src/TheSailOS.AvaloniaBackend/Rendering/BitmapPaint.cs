using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Colours taken from an image with bilinear filtering.</summary>
internal sealed class BitmapPaint(PixelBuffer bitmap, Matrix toBitmap, uint opacity) : Paint
{
    public override uint ColorAt(int x, int y)
    {
        Point point = new Point(x + 0.5, y + 0.5).Transform(toBitmap);
        double sourceX = point.X - 0.5;
        double sourceY = point.Y - 0.5;
        int left = (int)Math.Floor(sourceX);
        int top = (int)Math.Floor(sourceY);
        uint weightX = (uint)((sourceX - left) * 255);
        uint weightY = (uint)((sourceY - top) * 255);

        uint upper = Mix(Pixel(left, top), Pixel(left + 1, top), weightX);
        uint lower = Mix(Pixel(left, top + 1), Pixel(left + 1, top + 1), weightX);
        return PixelMath.Scale(Mix(upper, lower, weightY), opacity);
    }

    private static uint Mix(uint first, uint second, uint weight) =>
        PixelMath.Scale(first, 255 - weight) + PixelMath.Scale(second, weight);

    private uint Pixel(int x, int y) =>
        (uint)bitmap.Pixels[(Math.Clamp(y, 0, bitmap.Height - 1) * bitmap.Width) + Math.Clamp(x, 0, bitmap.Width - 1)];
}
