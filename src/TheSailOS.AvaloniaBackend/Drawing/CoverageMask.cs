using Avalonia;
using Avalonia.Media;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>Stored coverage of a shape: a glyph, or a clip that is not a plain rectangle.</summary>
internal sealed class CoverageMask : IRowMask
{
    private readonly byte[] _data;

    private CoverageMask(PixelRect bounds)
    {
        Bounds = bounds;
        _data = new byte[bounds.Width * bounds.Height];
    }

    public PixelRect Bounds { get; }

    /// <summary>One byte per pixel, row by row.</summary>
    public byte[] Data => _data;

    public void GetRow(int x, int y, Span<byte> coverage)
    {
        coverage.Clear();
        PixelRect common = new PixelRect(x, y, coverage.Length, 1).Intersect(Bounds);
        if (common.Width > 0 && common.Height > 0)
        {
            Row(common.X, y, common.Width).CopyTo(coverage[(common.X - x)..]);
        }
    }

    public static CoverageMask CreateEmpty() => new(default);

    public static CoverageMask Create(
        Rasterizer rasterizer, FlatPath path, FillRule fillRule, PixelRect bounds)
    {
        var mask = new CoverageMask(bounds);
        var sink = new Writer(mask);
        rasterizer.Fill(path, fillRule, bounds, ref sink);
        return mask;
    }

    /// <summary>The coverage of <paramref name="width"/> pixels from (<paramref name="x"/>, <paramref name="y"/>), which must lie inside.</summary>
    public Span<byte> Row(int x, int y, int width) =>
        _data.AsSpan(((y - Bounds.Y) * Bounds.Width) + x - Bounds.X, width);

    /// <summary>The part that both masks cover, limited to <paramref name="bounds"/>.</summary>
    public CoverageMask Intersect(CoverageMask other, PixelRect bounds)
    {
        var result = new CoverageMask(bounds);
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            Span<byte> target = result.Row(bounds.X, y, bounds.Width);
            ReadOnlySpan<byte> first = Row(bounds.X, y, bounds.Width);
            ReadOnlySpan<byte> second = other.Row(bounds.X, y, bounds.Width);
            for (int x = 0; x < target.Length; x++)
            {
                target[x] = (byte)(((first[x] * second[x]) + 127) / 255);
            }
        }

        return result;
    }

    private readonly struct Writer(CoverageMask mask) : ICoverageSink
    {
        public void Row(int y, int left, ReadOnlySpan<byte> coverage) =>
            coverage.CopyTo(mask.Row(left, y, coverage.Length));
    }
}
