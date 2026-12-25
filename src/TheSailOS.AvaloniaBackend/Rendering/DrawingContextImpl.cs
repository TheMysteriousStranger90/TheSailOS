using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>
/// Draws for Avalonia into a <see cref="PixelBuffer"/>. Not supported yet: box shadows, image and
/// visual brushes; they are skipped.
/// </summary>
internal sealed class DrawingContextImpl : IDrawingContextImpl
{
    private const int LinesPerPixel = 4;

    private readonly Rasterizer _rasterizer = new();
    private readonly Stack<Clip> _clips = [];
    private readonly Stack<Layer> _layers = [];
    private readonly Action? _onDisposed;
    private Surface _surface;
    private Clip _clip;

    public DrawingContextImpl(PixelBuffer target, Action? onDisposed = null)
    {
        _surface = new Surface(target, 0, 0);
        _clip = new Clip(_surface.Bounds, null);
        _onDisposed = onDisposed;
    }

    public Matrix Transform { get; set; } = Matrix.Identity;

    public void Dispose() => _onDisposed?.Invoke();

    public object? GetFeature(Type t) => null;

    public IDrawingContextLayerImpl CreateLayer(PixelSize size) => new LayerImpl(size, new Vector(96, 96));

    public void Clear(Color color)
    {
        int pixel = (int)PixelMath.Premultiply(color, 1);
        PixelRect area = _clip.Bounds;
        for (int y = area.Y; y < area.Bottom; y++)
        {
            _surface.Buffer.Row(y - _surface.Y).Slice(area.X - _surface.X, area.Width).Fill(pixel);
        }
    }

    public void DrawRectangle(IBrush? brush, IPen? pen, RoundedRect rect, BoxShadows boxShadows = default)
    {
        Fill(PathGeometryImpl.FromRectangle(rect), Paint.Create(brush, rect.Rect, Transform));

        if (pen is { Thickness: > 0 } && pen.DashStyle?.Dashes is not { Count: > 0 })
        {
            // The frame between two rectangles is sharper and cheaper than a stroked outline.
            double half = pen.Thickness / 2;
            RoundedRect outer = rect.Inflate(half, half);
            RoundedRect inner = rect.Deflate(half, half);
            using var builder = new PathGeometryImpl.Builder();
            builder.AddRoundedRectangle(outer);
            if (inner.Rect is { Width: > 0, Height: > 0 })
            {
                builder.AddRoundedRectangle(inner);
            }

            Fill(builder.ToPath(), Paint.Create(pen.Brush, outer.Rect, Transform));
        }
        else
        {
            Stroke(PathGeometryImpl.FromRectangle(rect), pen);
        }
    }

    public void DrawEllipse(IBrush? brush, IPen? pen, Rect rect) => DrawGeometry(brush, pen, PathGeometryImpl.FromEllipse(rect));

    public void DrawLine(IPen? pen, Point p1, Point p2) => Stroke(PathGeometryImpl.FromLine(p1, p2), pen);

    public void DrawGeometry(IBrush? brush, IPen? pen, IGeometryImpl geometry)
    {
        var shape = (GeometryImpl)geometry;
        Fill(shape, Paint.Create(brush, shape.Bounds, Transform));
        Stroke(shape, pen);
    }

    public void DrawRegion(IBrush? brush, IPen? pen, IPlatformRenderInterfaceRegion region) => throw RegionsNotSupported();

    public void DrawBitmap(IBitmapImpl source, double opacity, Rect sourceRect, Rect destRect)
    {
        if (source is not IPixelSource { Buffer: { Width: > 0, Height: > 0 } bitmap } || sourceRect.Width <= 0 || sourceRect.Height <= 0)
        {
            return;
        }

        Matrix fromBitmap = Matrix.CreateTranslation(-sourceRect.X, -sourceRect.Y)
            * Matrix.CreateScale(destRect.Width / sourceRect.Width, destRect.Height / sourceRect.Height)
            * Matrix.CreateTranslation(destRect.X, destRect.Y)
            * Transform;
        if (fromBitmap.TryInvert(out Matrix toBitmap))
        {
            Fill(PathGeometryImpl.FromRectangle(new RoundedRect(destRect)), new BitmapPaint(bitmap, toBitmap, ToByte(opacity)));
        }
    }

    public void DrawBitmap(IBitmapImpl source, IBrush opacityMask, Rect opacityMaskRect, Rect destRect)
    {
        PushOpacityMask(opacityMask, opacityMaskRect);
        DrawBitmap(source, 1, new Rect(source.PixelSize.ToSize(1)), destRect);
        PopOpacityMask();
    }

    public void DrawGlyphRun(IBrush? foreground, IGlyphRunImpl glyphRun)
    {
        var run = (GlyphRunImpl)glyphRun;
        if (Paint.Create(foreground, run.Bounds, Transform) is not { } paint)
        {
            return;
        }

        Matrix matrix = Transform;
        bool isUpright = matrix.M12 == 0 && matrix.M21 == 0 && matrix.M11 > 0 && Math.Abs(matrix.M11 - matrix.M22) < 1e-6 && !matrix.ContainsPerspective();
        if (!isUpright)
        {
            Fill(run.ToGeometry(), paint);
            return;
        }

        var sink = new PaintSink(_surface, paint, _clip.Mask);
        foreach (PositionedGlyph glyph in run.Glyphs)
        {
            Point position = glyph.Position.Transform(matrix);
            CoverageMask? mask = GlyphCache.Get(run.Typeface, glyph.Index, run.FontRenderingEmSize * matrix.M11, position.X, out int left);
            if (mask is null)
            {
                continue;
            }

            int top = (int)Math.Round(position.Y);
            PixelRect visible = mask.Bounds.Translate(new PixelVector(left, top)).Intersect(_clip.Bounds);
            for (int y = visible.Y; y < visible.Bottom; y++)
            {
                sink.Row(y, visible.X, mask.Row(visible.X - left, y - top, visible.Width));
            }
        }
    }

    public void PushClip(Rect clip)
    {
        if (IsAxisAligned(Transform))
        {
            Rect device = clip.TransformToAABB(Transform);
            int left = (int)Math.Round(device.X);
            int top = (int)Math.Round(device.Y);
            PushClip(new PixelRect(left, top, Math.Max(0, (int)Math.Round(device.Right) - left), Math.Max(0, (int)Math.Round(device.Bottom) - top)));
        }
        else
        {
            PushGeometryClip(PathGeometryImpl.FromRectangle(new RoundedRect(clip)));
        }
    }

    public void PushClip(RoundedRect clip)
    {
        if (clip.IsRounded)
        {
            PushGeometryClip(PathGeometryImpl.FromRectangle(clip));
        }
        else
        {
            PushClip(clip.Rect);
        }
    }

    public void PushClip(IPlatformRenderInterfaceRegion region) => throw RegionsNotSupported();

    public void PopClip() => _clip = _clips.Pop();

    public void PushGeometryClip(IGeometryImpl clip)
    {
        var shape = (GeometryImpl)clip;
        FlatPath path = shape.Flatten(Transform);
        PixelRect bounds = PixelRect.FromRect(path.GetBounds(), 1).Inflated().Intersect(_clip.Bounds);
        bounds = Normalize(bounds);
        CoverageMask mask = CoverageMask.Create(_rasterizer, path, shape.FillRule, bounds, LinesPerPixel);
        _clips.Push(_clip);
        _clip = new Clip(bounds, _clip.Mask is null ? mask : mask.Intersect(_clip.Mask, bounds));
    }

    public void PopGeometryClip() => PopClip();

    public void PushLayer(Rect bounds) => PushLayer(1, null);

    public void PopLayer() => ComposeLayer();

    public void PushOpacity(double opacity, Rect? bounds) => PushLayer(opacity, null);

    public void PopOpacity() => ComposeLayer();

    public void PushOpacityMask(IBrush mask, Rect bounds) => PushLayer(1, Paint.Create(mask, bounds, Transform) ?? new SolidPaint(0));

    public void PopOpacityMask() => ComposeLayer();

    public void PushRenderOptions(RenderOptions renderOptions)
    {
    }

    public void PopRenderOptions()
    {
    }

    public void PushTextOptions(TextOptions textOptions)
    {
    }

    public void PopTextOptions()
    {
    }

    private static NotSupportedException RegionsNotSupported() =>
        new("Regions are not supported: IPlatformRenderInterface.SupportsRegions is false.");

    private static bool IsAxisAligned(Matrix matrix) =>
        matrix.M12 == 0 && matrix.M21 == 0 && !matrix.ContainsPerspective();

    private static uint ToByte(double opacity) => (uint)Math.Clamp((int)Math.Round(opacity * 255), 0, 255);

    private static PixelRect Normalize(PixelRect rect) =>
        rect.Width <= 0 || rect.Height <= 0 ? new PixelRect(rect.X, rect.Y, 0, 0) : rect;

    private void Fill(GeometryImpl shape, Paint? paint)
    {
        if (paint is not null)
        {
            Fill(shape.Flatten(Transform), shape.FillRule, paint);
        }
    }

    private void Fill(FlatPath path, FillRule fillRule, Paint paint)
    {
        var sink = new PaintSink(_surface, paint, _clip.Mask);
        _rasterizer.Fill(path, fillRule, _clip.Bounds, LinesPerPixel, ref sink);
    }

    private void Stroke(GeometryImpl shape, IPen? pen)
    {
        if (pen is { Thickness: > 0 } && Paint.Create(pen.Brush, shape.Bounds.Inflate(pen.Thickness / 2), Transform) is { } paint)
        {
            Fill(shape.GetWidenedGeometry(pen) as GeometryImpl ?? shape, paint);
        }
    }

    private void PushClip(PixelRect device)
    {
        _clips.Push(_clip);
        _clip = _clip with { Bounds = Normalize(device.Intersect(_clip.Bounds)) };
    }

    /// <summary>Redirects drawing to an empty buffer the size of the clip until <see cref="ComposeLayer"/>.</summary>
    private void PushLayer(double opacity, Paint? mask)
    {
        _layers.Push(new Layer(_surface, ToByte(opacity), mask));
        PixelRect bounds = _clip.Bounds;
        _surface = new Surface(new PixelBuffer(bounds.Width, bounds.Height), bounds.X, bounds.Y);
    }

    private void ComposeLayer()
    {
        Surface source = _surface;
        Layer layer = _layers.Pop();
        _surface = layer.Parent;

        PixelRect bounds = source.Bounds;
        for (int y = bounds.Y; y < bounds.Bottom; y++)
        {
            ReadOnlySpan<uint> from = MemoryMarshal.Cast<int, uint>(source.Buffer.Row(y - bounds.Y));
            Span<uint> to = MemoryMarshal.Cast<int, uint>(_surface.Buffer.Row(y - _surface.Y)).Slice(bounds.X - _surface.X, bounds.Width);
            for (int x = 0; x < from.Length; x++)
            {
                if (from[x] == 0)
                {
                    continue;
                }

                uint opacity = layer.Mask is null
                    ? layer.Opacity
                    : ((layer.Mask.ColorAt(bounds.X + x, y) >> 24) * layer.Opacity) / 255;
                to[x] = PixelMath.Over(to[x], PixelMath.Scale(from[x], opacity));
            }
        }
    }

    /// <param name="Bounds">The device pixels that may change.</param>
    /// <param name="Mask">How much of each of them may change; covers at least <paramref name="Bounds"/>.</param>
    private readonly record struct Clip(PixelRect Bounds, CoverageMask? Mask);

    private readonly record struct Layer(Surface Parent, uint Opacity, Paint? Mask);
}
