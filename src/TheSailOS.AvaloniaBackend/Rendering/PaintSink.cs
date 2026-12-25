using System.Runtime.InteropServices;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Blends a paint into a surface wherever a shape covers it, through an optional clip.</summary>
internal readonly struct PaintSink(Surface surface, Paint paint, CoverageMask? clip) : ICoverageSink
{
    public void Row(int y, int left, ReadOnlySpan<byte> coverage)
    {
        Span<uint> target = MemoryMarshal.Cast<int, uint>(surface.Buffer.Row(y - surface.Y)).Slice(left - surface.X, coverage.Length);

        if (clip is not null)
        {
            ReadOnlySpan<byte> clipRow = clip.Row(left, y, coverage.Length);
            for (int i = 0; i < coverage.Length; i++)
            {
                uint combined = (((uint)coverage[i] * clipRow[i]) + 127) / 255;
                if (combined != 0)
                {
                    target[i] = PixelMath.Over(target[i], PixelMath.Scale(paint.ColorAt(left + i, y), combined));
                }
            }

            return;
        }

        if (paint.SolidColor is { } color)
        {
            BlendSolid(target, coverage, color);
            return;
        }

        for (int i = 0; i < coverage.Length; i++)
        {
            if (coverage[i] != 0)
            {
                target[i] = PixelMath.Over(target[i], PixelMath.Scale(paint.ColorAt(left + i, y), coverage[i]));
            }
        }
    }

    private static void BlendSolid(Span<uint> target, ReadOnlySpan<byte> coverage, uint color)
    {
        int i = 0;
        while (i < coverage.Length)
        {
            byte value = coverage[i];
            int run = coverage[i..].IndexOfAnyExcept(value);
            run = run < 0 ? coverage.Length - i : run;

            if (value != 0)
            {
                uint source = PixelMath.Scale(color, value);
                Span<uint> part = target.Slice(i, run);
                if (source >> 24 == 255)
                {
                    part.Fill(source);
                }
                else
                {
                    foreach (ref uint pixel in part)
                    {
                        pixel = PixelMath.Over(pixel, source);
                    }
                }
            }

            i += run;
        }
    }
}
