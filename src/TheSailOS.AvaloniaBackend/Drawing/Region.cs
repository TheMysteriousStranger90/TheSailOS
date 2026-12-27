using Avalonia;

namespace TheSailOS.AvaloniaBackend.Drawing;

/// <summary>An area made of rectangles that never overlap, so that drawing into each of them draws every pixel once.</summary>
internal sealed class Region
{
    private readonly List<PixelRect> _rects = [];

    public IReadOnlyList<PixelRect> Rects => _rects;

    public PixelRect Bounds { get; private set; }

    public void Clear()
    {
        _rects.Clear();
        Bounds = default;
    }

    public void Add(PixelRect rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        Bounds = _rects.Count == 0 ? rect : Bounds.Union(rect);
        var pending = new List<PixelRect> { rect };
        foreach (PixelRect existing in _rects)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                PixelRect part = pending[i];
                PixelRect common = part.Intersect(existing);
                if (common.Width <= 0 || common.Height <= 0)
                {
                    continue;
                }

                // What is left of the part: above, below, and beside the common area.
                pending.RemoveAt(i);
                AddIfNotEmpty(pending, part.X, part.Y, part.Right, common.Y);
                AddIfNotEmpty(pending, part.X, common.Bottom, part.Right, part.Bottom);
                AddIfNotEmpty(pending, part.X, common.Y, common.X, common.Bottom);
                AddIfNotEmpty(pending, common.Right, common.Y, part.Right, common.Bottom);
            }
        }

        _rects.AddRange(pending);
    }

    private static void AddIfNotEmpty(List<PixelRect> rects, int left, int top, int right, int bottom)
    {
        if (right > left && bottom > top)
        {
            rects.Add(new PixelRect(left, top, right - left, bottom - top));
        }
    }
}
