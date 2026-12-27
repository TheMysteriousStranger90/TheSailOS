using Avalonia.Media.Imaging;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Reads colours between the pixels of an image. For a much smaller picture it uses a reduced copy, so that no pixel is skipped.</summary>
internal readonly struct BitmapSampler
{
    private readonly PixelBuffer _pixels;
    private readonly double _scaleX;
    private readonly double _scaleY;
    private readonly bool _isNearest;

    /// <param name="source">The image.</param>
    /// <param name="step">How many pixels of the image lie between two pixels of the screen.</param>
    /// <param name="interpolation">Whether pixels are blended.</param>
    public BitmapSampler(IPixelSource source, double step, BitmapInterpolationMode interpolation)
    {
        _isNearest = interpolation == BitmapInterpolationMode.None;
        int level = _isNearest || step < 1.5 ? 0 : (int)Math.Round(Math.Log2(step));
        _pixels = source.GetLevel(level);
        _scaleX = (double)_pixels.Width / source.Buffer.Width;
        _scaleY = (double)_pixels.Height / source.Buffer.Height;
    }

    /// <param name="x">The place in the original image; pixel centres are at halves.</param>
    /// <param name="y">The place in the original image.</param>
    public uint Sample(double x, double y)
    {
        x *= _scaleX;
        y *= _scaleY;
        if (_isNearest)
        {
            return Pixel((int)Math.Floor(x), (int)Math.Floor(y));
        }

        x -= 0.5;
        y -= 0.5;
        int left = (int)Math.Floor(x);
        int top = (int)Math.Floor(y);
        uint weightX = (uint)(((x - left) * 255) + 0.5);
        uint weightY = (uint)(((y - top) * 255) + 0.5);
        uint upper = weightX == 0 ? Pixel(left, top) : Mix(Pixel(left, top), Pixel(left + 1, top), weightX);
        if (weightY == 0)
        {
            return upper;
        }

        uint lower = weightX == 0 ? Pixel(left, top + 1) : Mix(Pixel(left, top + 1), Pixel(left + 1, top + 1), weightX);
        return Mix(upper, lower, weightY);
    }

    /// <summary>Weights both colours at once, so that equal colours stay exactly as they are.</summary>
    private static uint Mix(uint first, uint second, uint weight)
    {
        uint inverse = 255 - weight;
        uint redBlue = ((first & 0x00FF00FF) * inverse) + ((second & 0x00FF00FF) * weight) + 0x00800080;
        uint alphaGreen = (((first >> 8) & 0x00FF00FF) * inverse) + (((second >> 8) & 0x00FF00FF) * weight) + 0x00800080;
        redBlue = ((redBlue + ((redBlue >> 8) & 0x00FF00FF)) >> 8) & 0x00FF00FF;
        alphaGreen = (alphaGreen + ((alphaGreen >> 8) & 0x00FF00FF)) & 0xFF00FF00;
        return redBlue | alphaGreen;
    }

    private uint Pixel(int x, int y) =>
        (uint)_pixels.Pixels[(Math.Clamp(y, 0, _pixels.Height - 1) * _pixels.Width) + Math.Clamp(x, 0, _pixels.Width - 1)];
}
