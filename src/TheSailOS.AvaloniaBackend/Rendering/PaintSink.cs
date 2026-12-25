using System.Runtime.InteropServices;
using Avalonia;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Blends a paint into a surface wherever a shape covers it and the clip allows it.</summary>
internal readonly struct PaintSink(Surface surface, Paint paint, Clip clip, RowScratch scratch) : ICoverageSink
{
    public void Row(int y, int left, ReadOnlySpan<byte> coverage)
    {
        if (clip.Region is null)
        {
            Blend(y, left, coverage);
            return;
        }

        foreach (PixelRect rect in clip.Region.Rects)
        {
            int start = Math.Max(left, rect.X);
            int end = Math.Min(left + coverage.Length, rect.Right);
            if (y >= rect.Y && y < rect.Bottom && end > start)
            {
                Blend(y, start, coverage[(start - left)..(end - left)]);
            }
        }
    }

    private void Blend(int y, int left, ReadOnlySpan<byte> coverage)
    {
        Span<uint> target = MemoryMarshal.Cast<int, uint>(surface.Buffer.Row(y - surface.Y)).Slice(left - surface.X, coverage.Length);

        if (clip.Mask is { } mask)
        {
            Span<byte> clipped = scratch.Clipped(coverage.Length);
            ReadOnlySpan<byte> clipRow = mask.Row(left, y, coverage.Length);
            for (int i = 0; i < clipped.Length; i++)
            {
                clipped[i] = (byte)(((coverage[i] * clipRow[i]) + 127) / 255);
            }

            coverage = clipped;
        }

        if (paint.SolidColor is { } color)
        {
            BlendSolid(target, coverage, color);
        }
        else
        {
            BlendColors(target, coverage, y, left);
        }
    }

    private void BlendColors(Span<uint> target, ReadOnlySpan<byte> coverage, int y, int left)
    {
        int first = coverage.IndexOfAnyExcept((byte)0);
        if (first < 0)
        {
            return;
        }

        int count = coverage.LastIndexOfAnyExcept((byte)0) + 1 - first;
        Span<uint> colors = scratch.Colors(count);
        paint.GetRow(left + first, y, colors);
        for (int i = 0; i < colors.Length; i++)
        {
            byte value = coverage[first + i];
            if (value != 0)
            {
                target[first + i] = PixelMath.Over(target[first + i], PixelMath.Scale(colors[i], value));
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
