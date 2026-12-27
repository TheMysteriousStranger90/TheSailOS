namespace TheSailOS.Core.Applications.Drawing;

/// <summary>
/// A picture on which somebody draws. A stroke goes from <see cref="Begin"/> over any number of <see cref="Continue"/>
/// to <see cref="End"/> and is one step for undo. A shape is drawn anew with each movement.
/// </summary>
public sealed class Picture
{
    public const int MaximumSize = 2048;
    public const int White = unchecked((int)0xFFFFFFFF);

    /// <summary>All steps together keep no more pixels than this, four bytes each.</summary>
    private const int MaximumUndoPixels = 6_000_000;

    /// <summary>How much red, green and blue may differ for a colour to be the same for <see cref="DrawingTool.Fill"/>.</summary>
    private const int FillTolerance = 48;

    private readonly int[] _pixels;

    /// <summary>The picture before the stroke that is being drawn.</summary>
    private readonly int[] _before;
    private readonly List<Step> _undo = [];
    private readonly List<Step> _redo = [];
    private DrawingTool _tool;
    private int _color;
    private int _size;
    private (int X, int Y) _start;
    private (int X, int Y) _last;
    private PixelArea _touched;
    private bool _isDrawing;

    public Picture(int width, int height)
        : this(width, height, CreateBlank(width, height))
    {
    }

    /// <param name="width">In pixels.</param>
    /// <param name="height">In pixels.</param>
    /// <param name="pixels">Row by row, each 0xAARRGGBB. The picture keeps and changes this array.</param>
    public Picture(int width, int height, int[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfNotEqual(pixels.Length, width * height);

        Width = width;
        Height = height;
        _pixels = pixels;
        _before = new int[pixels.Length];
    }

    public int Width { get; }

    public int Height { get; }

    public ReadOnlySpan<int> Pixels => _pixels;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Whether something is not saved.</summary>
    public bool IsChanged { get; private set; }

    private PixelArea Everything => new(0, 0, Width, Height);

    public int this[int x, int y] => _pixels[(y * Width) + x];

    /// <summary>Presses the pen on the paper.</summary>
    /// <param name="tool">Any but <see cref="DrawingTool.Picker"/>.</param>
    /// <param name="x">The column. It may be outside of the picture.</param>
    /// <param name="y">The row.</param>
    /// <param name="color">0xAARRGGBB; always opaque.</param>
    /// <param name="size">How thick the line is.</param>
    /// <returns>What has to be shown anew.</returns>
    public PixelArea Begin(DrawingTool tool, int x, int y, int color, int size)
    {
        if (_isDrawing)
        {
            End();
        }

        _pixels.CopyTo(_before, 0);
        _tool = tool;
        _color = tool == DrawingTool.Eraser ? White : color | unchecked((int)0xFF000000);
        _size = tool == DrawingTool.Pencil ? 1 : Math.Clamp(size, 1, 64);
        _start = _last = (x, y);
        _touched = default;
        _isDrawing = true;
        return tool == DrawingTool.Fill ? Touch(Fill(x, y)) : Continue(x, y);
    }

    /// <summary>Moves the pen.</summary>
    /// <returns>What has to be shown anew.</returns>
    public PixelArea Continue(int x, int y)
    {
        if (!_isDrawing || _tool == DrawingTool.Fill)
        {
            return default;
        }

        PixelArea changed;
        if (_tool is DrawingTool.Pencil or DrawingTool.Brush or DrawingTool.Eraser)
        {
            changed = Touch(DrawLine(_last, (x, y)));
        }
        else
        {
            // The shape of the last movement disappears first.
            PixelArea old = _touched;
            Copy(_before, _pixels, old);
            _touched = default;
            PixelArea drawn = _tool switch
            {
                DrawingTool.Line => DrawLine(_start, (x, y)),
                DrawingTool.Rectangle => DrawRectangle(_start, (x, y)),
                _ => DrawEllipse(_start, (x, y)),
            };
            changed = old.Union(Touch(drawn));
        }

        _last = (x, y);
        return changed;
    }

    /// <summary>Lifts the pen.</summary>
    public void End()
    {
        if (!_isDrawing)
        {
            return;
        }

        _isDrawing = false;
        if (!_touched.IsEmpty)
        {
            Remember(Take(_before, _touched));
        }
    }

    /// <summary>Makes the whole picture white.</summary>
    public PixelArea Clear()
    {
        End();
        Remember(Take(_pixels, Everything));
        Array.Fill(_pixels, White);
        return Everything;
    }

    /// <returns>What has to be shown anew.</returns>
    public PixelArea Undo() => Exchange(_undo, _redo);

    /// <returns>What has to be shown anew.</returns>
    public PixelArea Redo() => Exchange(_redo, _undo);

    public void MarkSaved() => IsChanged = false;

    private static int[] CreateBlank(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, MaximumSize);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, MaximumSize);
        int[] pixels = new int[width * height];
        Array.Fill(pixels, White);
        return pixels;
    }

    private PixelArea Touch(PixelArea area)
    {
        _touched = _touched.Union(area);
        return area;
    }

    private void Remember(Step step)
    {
        IsChanged = true;
        _redo.Clear();
        _undo.Add(step);
        while (_undo.Count > 1 && _undo.Sum(kept => (long)kept.Pixels.Length) > MaximumUndoPixels)
        {
            _undo.RemoveAt(0);
        }
    }

    private Step Take(int[] pixels, PixelArea area)
    {
        int[] taken = new int[area.Width * area.Height];
        for (int row = 0; row < area.Height; row++)
        {
            pixels.AsSpan(((area.Top + row) * Width) + area.Left, area.Width).CopyTo(taken.AsSpan(row * area.Width));
        }

        return new Step(area, taken);
    }

    private PixelArea Exchange(List<Step> from, List<Step> to)
    {
        End();
        if (from.Count == 0)
        {
            return default;
        }

        Step step = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(Take(_pixels, step.Area));
        for (int row = 0; row < step.Area.Height; row++)
        {
            step.Pixels.AsSpan(row * step.Area.Width, step.Area.Width).CopyTo(_pixels.AsSpan(((step.Area.Top + row) * Width) + step.Area.Left));
        }

        IsChanged = true;
        return step.Area;
    }

    private void Copy(int[] source, int[] target, PixelArea area)
    {
        for (int row = area.Top; row < area.Bottom; row++)
        {
            int start = (row * Width) + area.Left;
            source.AsSpan(start, area.Width).CopyTo(target.AsSpan(start));
        }
    }

    /// <summary>Puts a colour over a pixel.</summary>
    /// <param name="index">The pixel.</param>
    /// <param name="coverage">How much of it is covered, from 0 to 1.</param>
    private void Blend(int index, double coverage)
    {
        if (coverage >= 1)
        {
            _pixels[index] = _color;
            return;
        }

        // Along a stroke the edges of many circles lie on the same pixel. Only the strongest counts, against the old picture.
        int old = _before[index];
        int mixed = unchecked((int)0xFF000000) | Mix(16) | Mix(8) | Mix(0);
        int now = _pixels[index];
        if (Distance(mixed, old) > Distance(now, old))
        {
            _pixels[index] = mixed;
        }

        int Mix(int shift)
        {
            int below = (old >> shift) & 0xFF;
            return (int)Math.Round(below + ((((_color >> shift) & 0xFF) - below) * coverage)) << shift;
        }

        static int Distance(int one, int other) =>
            Math.Abs(((one >> 16) & 0xFF) - ((other >> 16) & 0xFF)) + Math.Abs(((one >> 8) & 0xFF) - ((other >> 8) & 0xFF)) + Math.Abs((one & 0xFF) - (other & 0xFF));
    }

    /// <summary>A line with round ends: all pixels that are near enough to it.</summary>
    private PixelArea DrawLine((int X, int Y) from, (int X, int Y) to)
    {
        double radius = _size / 2.0;
        int reach = (int)Math.Ceiling(radius) + 1;
        PixelArea area = new PixelArea(
            Math.Min(from.X, to.X) - reach, Math.Min(from.Y, to.Y) - reach, Math.Max(from.X, to.X) + reach + 1, Math.Max(from.Y, to.Y) + reach + 1).Intersect(Everything);
        double dx = to.X - from.X;
        double dy = to.Y - from.Y;
        double length = (dx * dx) + (dy * dy);
        bool isSoft = _tool == DrawingTool.Brush || (_tool == DrawingTool.Line && _size > 1);
        for (int y = area.Top; y < area.Bottom; y++)
        {
            // Only the part of the row that the line can reach; a long line has a large area around it.
            (int left, int right) = GetReach(y);
            for (int x = left; x < right; x++)
            {
                double along = length == 0 ? 0 : Math.Clamp((((x - from.X) * dx) + ((y - from.Y) * dy)) / length, 0, 1);
                double offX = x - from.X - (along * dx);
                double offY = y - from.Y - (along * dy);
                double distance = Math.Sqrt((offX * offX) + (offY * offY));
                double coverage = isSoft ? radius + 0.5 - distance : distance <= Math.Max(radius - 0.25, 0.5) ? 1 : 0;
                if (coverage > 0)
                {
                    Blend((y * Width) + x, coverage);
                }
            }
        }

        return area;

        (int Left, int Right) GetReach(int y)
        {
            if (Math.Abs(dy) < 1)
            {
                return (area.Left, area.Right);
            }

            double one = from.X + (dx * Math.Clamp((y - reach - from.Y) / dy, 0, 1));
            double other = from.X + (dx * Math.Clamp((y + reach - from.Y) / dy, 0, 1));
            return (Math.Max(area.Left, (int)Math.Min(one, other) - reach), Math.Min(area.Right, (int)Math.Ceiling(Math.Max(one, other)) + reach + 1));
        }
    }

    private PixelArea DrawRectangle((int X, int Y) from, (int X, int Y) to)
    {
        PixelArea outside = Around(from, to);
        PixelArea inside = new(outside.Left + _size, outside.Top + _size, outside.Right - _size, outside.Bottom - _size);
        PixelArea area = outside.Intersect(Everything);
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                if (y >= inside.Top && y < inside.Bottom && x >= inside.Left && x < inside.Right)
                {
                    x = Math.Min(inside.Right, area.Right) - 1;
                    continue;
                }

                _pixels[(y * Width) + x] = _color;
            }
        }

        return area;
    }

    private PixelArea DrawEllipse((int X, int Y) from, (int X, int Y) to)
    {
        PixelArea outside = Around(from, to);
        PixelArea area = outside.Intersect(Everything);
        double centerX = (outside.Left + outside.Right) / 2.0;
        double centerY = (outside.Top + outside.Bottom) / 2.0;
        double radiusX = outside.Width / 2.0;
        double radiusY = outside.Height / 2.0;
        for (int y = area.Top; y < area.Bottom; y++)
        {
            for (int x = area.Left; x < area.Right; x++)
            {
                double coverage = Math.Min(
                    Inside(x + 0.5 - centerX, y + 0.5 - centerY, radiusX, radiusY),
                    1 - Inside(x + 0.5 - centerX, y + 0.5 - centerY, radiusX - _size, radiusY - _size));
                if (coverage > 0)
                {
                    Blend((y * Width) + x, coverage);
                }
            }
        }

        return area;

        // How much of a pixel is inside: the distance from the edge, near enough.
        static double Inside(double x, double y, double radiusX, double radiusY)
        {
            if (radiusX <= 0 || radiusY <= 0)
            {
                return 0;
            }

            double nearness = Math.Sqrt((x * x / (radiusX * radiusX)) + (y * y / (radiusY * radiusY)));
            double slope = Math.Sqrt((x * x / Math.Pow(radiusX, 4)) + (y * y / Math.Pow(radiusY, 4)));
            return nearness == 0 ? 1 : Math.Clamp(0.5 - ((nearness - 1) * nearness / slope), 0, 1);
        }
    }

    private static PixelArea Around((int X, int Y) one, (int X, int Y) other) =>
        new(Math.Min(one.X, other.X), Math.Min(one.Y, other.Y), Math.Max(one.X, other.X) + 1, Math.Max(one.Y, other.Y) + 1);

    /// <summary>
    /// Colours everything that is connected and has nearly the same colour, so that nothing stays along the soft edge of
    /// a brush. Row by row, without recursion.
    /// </summary>
    private PixelArea Fill(int startX, int startY)
    {
        if (startX < 0 || startX >= Width || startY < 0 || startY >= Height || this[startX, startY] == _color)
        {
            return default;
        }

        int old = this[startX, startY];
        PixelArea area = default;
        var waiting = new Stack<(int X, int Y)>();
        waiting.Push((startX, startY));
        while (waiting.TryPop(out (int X, int Y) place))
        {
            Span<int> row = _pixels.AsSpan(place.Y * Width, Width);
            if (!IsLike(row[place.X]))
            {
                continue;
            }

            int left = place.X;
            while (left > 0 && IsLike(row[left - 1]))
            {
                left--;
            }

            int right = place.X + 1;
            while (right < Width && IsLike(row[right]))
            {
                right++;
            }

            row[left..right].Fill(_color);
            area = area.Union(new PixelArea(left, place.Y, right, place.Y + 1));
            foreach (int y in (ReadOnlySpan<int>)[place.Y - 1, place.Y + 1])
            {
                if (y < 0 || y >= Height)
                {
                    continue;
                }

                // One start for each piece of the neighbouring row.
                Span<int> neighbour = _pixels.AsSpan(y * Width, Width);
                for (int x = left; x < right; x++)
                {
                    if (IsLike(neighbour[x]) && (x == left || !IsLike(neighbour[x - 1])))
                    {
                        waiting.Push((x, y));
                    }
                }
            }
        }

        return area;

        // What has the new colour already is done.
        bool IsLike(int pixel) => pixel != _color
            && Math.Abs(((pixel >> 16) & 0xFF) - ((old >> 16) & 0xFF)) <= FillTolerance
            && Math.Abs(((pixel >> 8) & 0xFF) - ((old >> 8) & 0xFF)) <= FillTolerance
            && Math.Abs((pixel & 0xFF) - (old & 0xFF)) <= FillTolerance;
    }

    /// <param name="Area">What it changes.</param>
    /// <param name="Pixels">What was there, row by row.</param>
    private sealed record Step(PixelArea Area, int[] Pixels);
}
