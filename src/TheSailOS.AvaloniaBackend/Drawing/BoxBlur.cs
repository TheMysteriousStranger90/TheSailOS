namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>Blurs with three box filters in a row, which is hard to tell from a Gaussian and takes the same time for any radius.</summary>
internal static class BoxBlur
{
    private const int Passes = 3;

    /// <summary>How far a blur reaches, in pixels.</summary>
    public static int GetMargin(double sigma) => sigma <= 0 ? 0 : (int)Math.Ceiling(3 * sigma);

    /// <summary>Blurs one byte per pixel in place.</summary>
    public static void Blur(byte[] data, int width, int height, double sigma)
    {
        byte[] line = new byte[Math.Max(width, height)];
        foreach (int radius in GetRadii(sigma))
        {
            for (int y = 0; y < height; y++)
            {
                BlurLine(data, y * width, 1, width, radius, line);
            }

            for (int x = 0; x < width; x++)
            {
                BlurLine(data, x, width, height, radius, line);
            }
        }
    }

    /// <summary>Blurs premultiplied pixels in place.</summary>
    public static void Blur(PixelBuffer buffer, double sigma)
    {
        int[] pixels = buffer.Pixels;
        int[] line = new int[Math.Max(buffer.Width, buffer.Height)];
        foreach (int radius in GetRadii(sigma))
        {
            for (int y = 0; y < buffer.Height; y++)
            {
                BlurLine(pixels, y * buffer.Width, 1, buffer.Width, radius, line);
            }

            for (int x = 0; x < buffer.Width; x++)
            {
                BlurLine(pixels, x, buffer.Width, buffer.Height, radius, line);
            }
        }
    }

    /// <summary>The radii of the boxes that together have the variance of the Gaussian.</summary>
    private static int[] GetRadii(double sigma)
    {
        if (sigma <= 0)
        {
            return [];
        }

        double variance = 12 * sigma * sigma;
        int lower = (int)Math.Floor(Math.Sqrt((variance / Passes) + 1));
        lower -= lower % 2 == 0 ? 1 : 0;
        double lowerCount = (variance - (Passes * lower * lower) - (4 * Passes * lower) - (3 * Passes)) / ((-4 * lower) - 4);
        return [.. Enumerable.Range(0, Passes).Select(pass => (pass < Math.Round(lowerCount) ? lower : lower + 2) / 2)];
    }

    private static void BlurLine(byte[] data, int start, int step, int count, int radius, byte[] line)
    {
        int size = (2 * radius) + 1;
        int sum = 0;
        for (int i = 0; i < count; i++)
        {
            line[i] = data[start + (i * step)];
        }

        for (int i = 0; i < Math.Min(radius, count); i++)
        {
            sum += line[i];
        }

        for (int i = 0; i < count; i++)
        {
            sum += i + radius < count ? line[i + radius] : 0;
            data[start + (i * step)] = (byte)((sum + radius) / size);
            sum -= i - radius >= 0 ? line[i - radius] : 0;
        }
    }

    private static void BlurLine(int[] data, int start, int step, int count, int radius, int[] line)
    {
        int size = (2 * radius) + 1;
        int alpha = 0, red = 0, green = 0, blue = 0;
        for (int i = 0; i < count; i++)
        {
            line[i] = data[start + (i * step)];
        }

        for (int i = 0; i < Math.Min(radius, count); i++)
        {
            Add(line[i], 1);
        }

        for (int i = 0; i < count; i++)
        {
            if (i + radius < count)
            {
                Add(line[i + radius], 1);
            }

            data[start + (i * step)] = (Mean(alpha) << 24) | (Mean(red) << 16) | (Mean(green) << 8) | Mean(blue);
            if (i - radius >= 0)
            {
                Add(line[i - radius], -1);
            }
        }

        int Mean(int sum) => (sum + radius) / size;

        void Add(int pixel, int sign)
        {
            alpha += sign * ((pixel >> 24) & 0xFF);
            red += sign * ((pixel >> 16) & 0xFF);
            green += sign * ((pixel >> 8) & 0xFF);
            blue += sign * (pixel & 0xFF);
        }
    }
}
