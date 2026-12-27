using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Imaging;

internal static class ImageReducer
{
    /// <summary>Makes an image half as wide and high; each pixel is the mean of up to four.</summary>
    public static PixelBuffer Halve(PixelBuffer source)
    {
        var result = new PixelBuffer(Math.Max(1, source.Width / 2), Math.Max(1, source.Height / 2));
        for (int y = 0; y < result.Height; y++)
        {
            Span<int> upper = source.Row(Math.Min(2 * y, source.Height - 1));
            Span<int> lower = source.Row(Math.Min((2 * y) + 1, source.Height - 1));
            Span<int> target = result.Row(y);
            for (int x = 0; x < target.Length; x++)
            {
                int left = Math.Min(2 * x, source.Width - 1);
                int right = Math.Min((2 * x) + 1, source.Width - 1);
                target[x] = (int)Mean((uint)upper[left], (uint)upper[right], (uint)lower[left], (uint)lower[right]);
            }
        }

        return result;
    }

    private static uint Mean(uint a, uint b, uint c, uint d)
    {
        const uint Mask = 0x00FF00FF;
        const uint Rounding = 0x00020002;
        uint redBlue = (((a & Mask) + (b & Mask) + (c & Mask) + (d & Mask) + Rounding) >> 2) & Mask;
        uint alphaGreen = ((((a >> 8) & Mask) + ((b >> 8) & Mask) + ((c >> 8) & Mask) + ((d >> 8) & Mask) + Rounding) >> 2) & Mask;
        return redBlue | (alphaGreen << 8);
    }
}
