namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>
/// Reuses the buffers of temporary layers. A layer can be as large as the screen, and one is needed in each
/// frame of a fading window: the collector of the kernel would have nothing else to do.
/// </summary>
internal static class BufferPool
{
    private const int MaximumBuffers = 6;

    private static readonly List<int[]> s_free = [];

    /// <summary>An empty (transparent) buffer.</summary>
    public static PixelBuffer Rent(int width, int height)
    {
        int length = width * height;
        int best = -1;
        for (int i = 0; i < s_free.Count; i++)
        {
            if (s_free[i].Length >= length && (best < 0 || s_free[i].Length < s_free[best].Length))
            {
                best = i;
            }
        }

        if (best < 0)
        {
            return new PixelBuffer(width, height);
        }

        int[] pixels = s_free[best];
        s_free.RemoveAt(best);
        Array.Clear(pixels, 0, length);
        return new PixelBuffer(width, height, pixels);
    }

    /// <summary>Lets go of all buffers, because the screen gets another size.</summary>
    public static void Clear() => s_free.Clear();

    public static void Return(PixelBuffer buffer)
    {
        if (s_free.Count == MaximumBuffers)
        {
            // The smallest one is the easiest to make again.
            s_free.Remove(s_free.MinBy(pixels => pixels.Length)!);
        }

        s_free.Add(buffer.Pixels);
    }
}
