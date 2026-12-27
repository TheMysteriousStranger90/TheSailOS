using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>An image drawn once.</summary>
/// <param name="source">The image.</param>
/// <param name="toBitmap">From device pixels to pixels of the image; without perspective.</param>
/// <param name="opacity">From 0 to 255.</param>
/// <param name="interpolation">Whether pixels are blended.</param>
internal sealed class BitmapPaint(IPixelSource source, Matrix toBitmap, uint opacity, BitmapInterpolationMode interpolation) : Paint
{
    private readonly BitmapSampler _sampler = new(source, Math.Sqrt(Math.Abs(toBitmap.GetDeterminant())), interpolation);

    /// <summary>One pixel of the image is exactly one pixel of the screen.</summary>
    private readonly bool _isCopy = toBitmap.M11 == 1 && toBitmap.M22 == 1 && toBitmap.M12 == 0 && toBitmap.M21 == 0
        && toBitmap.M31 == Math.Floor(toBitmap.M31) && toBitmap.M32 == Math.Floor(toBitmap.M32);

    public override void GetRow(int x, int y, Span<uint> colors)
    {
        int left = x + (int)toBitmap.M31;
        int row = y + (int)toBitmap.M32;
        PixelBuffer buffer = source.Buffer;
        if (_isCopy && left >= 0 && left + colors.Length <= buffer.Width && row >= 0 && row < buffer.Height)
        {
            MemoryMarshal.Cast<int, uint>(buffer.Row(row)).Slice(left, colors.Length).CopyTo(colors);
        }
        else
        {
            Point point = new Point(x + 0.5, y + 0.5).Transform(toBitmap);
            for (int i = 0; i < colors.Length; i++)
            {
                colors[i] = _sampler.Sample(point.X + (i * toBitmap.M11), point.Y + (i * toBitmap.M12));
            }
        }

        if (opacity != 255)
        {
            foreach (ref uint color in colors)
            {
                color = PixelMath.Scale(color, opacity);
            }
        }
    }
}
