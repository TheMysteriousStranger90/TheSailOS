using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>Arithmetic on premultiplied 0xAARRGGBB pixels, two channels at a time.</summary>
internal static class PixelMath
{
    public static uint Premultiply(Color color, double opacity)
    {
        uint alpha = (uint)Math.Clamp((int)Math.Round(color.A * opacity), 0, 255);
        uint opaque = 0xFF000000u | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
        return Scale(opaque, alpha);
    }

    /// <summary>Multiplies every channel by <paramref name="factor"/> / 255, rounded.</summary>
    public static uint Scale(uint pixel, uint factor)
    {
        if (factor == 255)
        {
            return pixel;
        }

        uint redBlue = ((pixel & 0x00FF00FF) * factor) + 0x00800080;
        uint alphaGreen = (((pixel >> 8) & 0x00FF00FF) * factor) + 0x00800080;
        redBlue = ((redBlue + ((redBlue >> 8) & 0x00FF00FF)) >> 8) & 0x00FF00FF;
        alphaGreen = (alphaGreen + ((alphaGreen >> 8) & 0x00FF00FF)) & 0xFF00FF00;
        return redBlue | alphaGreen;
    }

    /// <summary>Lays <paramref name="source"/> over <paramref name="destination"/>.</summary>
    public static uint Over(uint destination, uint source)
    {
        uint alpha = source >> 24;
        return alpha switch
        {
            255 => source,
            0 => destination,
            _ => source + Scale(destination, 255 - alpha),
        };
    }
}
