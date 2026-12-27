using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Rendering;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>
/// A rounded rectangle, blurred or not. Only the corners and one row and column between them are stored, since
/// everything else repeats them; so the shadow of a large window costs as little as that of a button.
/// </summary>
internal sealed class RoundedMask
{
    private const int MaximumCached = 64;

    private static readonly Dictionary<Key, RoundedMask> s_cache = [];
    private static readonly Rasterizer s_rasterizer = new();

    private readonly byte[] _data;
    private readonly int _storedWidth;
    private readonly int _storedHeight;
    private readonly int _width;
    private readonly int _height;
    private readonly int _corner;

    private RoundedMask(Key key)
    {
        Margin = BoxBlur.GetMargin(key.Sigma);
        _width = key.Width + (2 * Margin);
        _height = key.Height + (2 * Margin);

        // In the middle of the stored part neither a corner nor the blur of an edge may be visible.
        double radius = new[] { key.TopLeft, key.TopRight, key.BottomRight, key.BottomLeft }.Max(corner => Math.Max(corner.X, corner.Y));
        _corner = (int)Math.Ceiling(radius) + (2 * Margin) + 1;
        _storedWidth = Math.Min(_width, (2 * _corner) + 1);
        _storedHeight = Math.Min(_height, (2 * _corner) + 1);

        var shape = new RoundedRect(
            new Rect(Margin, Margin, _storedWidth - (2 * Margin), _storedHeight - (2 * Margin)),
            key.TopLeft, key.TopRight, key.BottomRight, key.BottomLeft);
        CoverageMask mask = CoverageMask.Create(
            s_rasterizer, PathGeometryImpl.FromRectangle(shape).Flatten(Matrix.Identity), FillRule.NonZero, new PixelRect(0, 0, _storedWidth, _storedHeight));
        _data = mask.Data;
        BoxBlur.Blur(_data, _storedWidth, _storedHeight, key.Sigma);
    }

    /// <summary>How far the blur reaches out of the rectangle.</summary>
    public int Margin { get; }

    public static RoundedMask Get(int width, int height, RoundedRect radii, double sigma)
    {
        var key = new Key(width, height, radii.RadiiTopLeft, radii.RadiiTopRight, radii.RadiiBottomRight, radii.RadiiBottomLeft, Math.Round(sigma, 2));
        if (!s_cache.TryGetValue(key, out RoundedMask? mask))
        {
            if (s_cache.Count == MaximumCached)
            {
                s_cache.Clear();
            }

            mask = new RoundedMask(key);
            s_cache.Add(key, mask);
        }

        return mask;
    }

    /// <summary>The mask with its rectangle, without the blur around it, at a place on the screen.</summary>
    public IRowMask At(int left, int top) => new Placed(this, left - Margin, top - Margin);

    private static int ToStored(int position, int length, int stored, int corner) =>
        length == stored || position < corner ? position
        : position >= length - corner ? position - length + stored
        : corner;

    private readonly record struct Key(
        int Width, int Height, Vector TopLeft, Vector TopRight, Vector BottomRight, Vector BottomLeft, double Sigma);

    private sealed class Placed(RoundedMask mask, int left, int top) : IRowMask
    {
        public PixelRect Bounds { get; } = new(left, top, mask._width, mask._height);

        public void GetRow(int x, int y, Span<byte> coverage)
        {
            if (y < top || y >= Bounds.Bottom)
            {
                coverage.Clear();
                return;
            }

            ReadOnlySpan<byte> row = mask._data.AsSpan(
                ToStored(y - top, mask._height, mask._storedHeight, mask._corner) * mask._storedWidth, mask._storedWidth);
            int position = x - left;
            for (int i = 0; i < coverage.Length;)
            {
                int column = position + i;
                if (column < 0 || column >= mask._width)
                {
                    int empty = Math.Min(coverage.Length - i, column < 0 ? -column : int.MaxValue);
                    coverage.Slice(i, empty).Clear();
                    i += empty;
                    continue;
                }

                bool isMiddle = mask._width != mask._storedWidth && column >= mask._corner && column < mask._width - mask._corner;
                int end = isMiddle ? mask._width - mask._corner : column + 1;
                int count = Math.Min(end - column, coverage.Length - i);
                coverage.Slice(i, count).Fill(row[ToStored(column, mask._width, mask._storedWidth, mask._corner)]);
                i += count;
            }
        }
    }
}
