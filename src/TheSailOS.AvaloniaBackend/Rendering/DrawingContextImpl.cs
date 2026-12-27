using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;
using TheSailOS.AvaloniaBackend.Text;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Draws for Avalonia into a <see cref="PixelBuffer"/>. Layers and shadows are in the other half.</summary>
internal sealed partial class DrawingContextImpl : IDrawingContextImplWithEffects
{
    private readonly Rasterizer _rasterizer = new();
    private readonly Stack<Clip> _clips = [];
    private readonly Stack<Layer> _layers = [];
    private readonly Stack<RenderOptions> _options = [];
    private readonly RowScratch _scratch = new();
    private readonly Action<DrawingContextImpl>? _onDisposed;
    private readonly Region _painted = new();
    private readonly PixelBuffer _frame;
    private Surface _surface;
    private Clip _clip;
    private RenderOptions _renderOptions;

    public DrawingContextImpl(PixelBuffer target, Action<DrawingContextImpl>? onDisposed = null)
    {
        _frame = target;
        _surface = new Surface(target, 0, 0);
        _clip = new Clip(_surface.Bounds, null, null);
        _onDisposed = onDisposed;
    }

    public Matrix Transform { get; set; } = Matrix.Identity;

    /// <summary>The device pixels that may have changed.</summary>
    public Region Painted => _painted;

    public void Dispose() => _onDisposed?.Invoke(this);

    public object? GetFeature(Type t) => null;

    public IDrawingContextLayerImpl CreateLayer(PixelSize size) => new LayerImpl(size, new Vector(96, 96));

    public void Clear(Color color)
    {
        int pixel = (int)PixelMath.Premultiply(color, 1);
        NotePainted();
        foreach (PixelRect rect in _clip.Region?.Rects ?? [_clip.Bounds])
        {
            PixelRect area = Normalize(rect.Intersect(_clip.Bounds));
            for (int y = area.Y; y < area.Bottom; y++)
            {
                _surface.Buffer.Row(y - _surface.Y).Slice(area.X - _surface.X, area.Width).Fill(pixel);
            }
        }
    }

    public void DrawRectangle(IBrush? brush, IPen? pen, RoundedRect rect, BoxShadows boxShadows = default)
    {
        DrawShadows(rect, boxShadows, isInset: false);
        FillRectangle(rect, CreatePaint(brush, rect.Rect));
        DrawShadows(rect, boxShadows, isInset: true);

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

            Fill(builder.ToPath(), CreatePaint(pen.Brush, outer.Rect));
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
        Fill(shape, CreatePaint(brush, shape.Bounds));
        Stroke(shape, pen);
    }

    public void DrawRegion(IBrush? brush, IPen? pen, IPlatformRenderInterfaceRegion region)
    {
        // Regions are in device pixels.
        Matrix transform = Transform;
        Transform = Matrix.Identity;
        foreach (PixelRect rect in ((RegionImpl)region).Region.Rects)
        {
            DrawRectangle(brush, pen, new RoundedRect(rect.ToRect(1)));
        }

        Transform = transform;
    }

    public void DrawBitmap(IBitmapImpl source, double opacity, Rect sourceRect, Rect destRect)
    {
        if (source is not IPixelSource { Buffer: { Width: > 0, Height: > 0 } } bitmap || sourceRect.Width <= 0 || sourceRect.Height <= 0)
        {
            return;
        }

        Matrix fromBitmap = Matrix.CreateTranslation(-sourceRect.X, -sourceRect.Y)
            * Matrix.CreateScale(destRect.Width / sourceRect.Width, destRect.Height / sourceRect.Height)
            * Matrix.CreateTranslation(destRect.X, destRect.Y)
            * Transform;
        if (fromBitmap.TryInvert(out Matrix toBitmap))
        {
            FillRectangle(new RoundedRect(destRect), new BitmapPaint(bitmap, toBitmap, ToByte(opacity), _renderOptions.BitmapInterpolationMode));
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
        if (CreatePaint(foreground, run.Bounds) is not { } paint)
        {
            return;
        }

        Matrix matrix = Transform;
        bool isUpright = IsAxisAligned(matrix) && matrix.M11 > 0 && Math.Abs(matrix.M11 - matrix.M22) < 1e-6;
        if (!isUpright)
        {
            Fill(run.ToGeometry(), paint);
            return;
        }

        NotePainted();
        PaintSink sink = CreateSink(paint);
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
            PushClip(ToPixels(clip));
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

    public void PushClip(IPlatformRenderInterfaceRegion region)
    {
        Region changed = ((RegionImpl)region).Region;
        _clips.Push(_clip);
        _clip = changed.Rects.Count == 1
            ? _clip with { Bounds = Normalize(changed.Bounds.Intersect(_clip.Bounds)) }
            : _clip with { Bounds = Normalize(changed.Bounds.Intersect(_clip.Bounds)), Region = changed };
    }

    public void PopClip() => _clip = _clips.Pop();

    public void PushGeometryClip(IGeometryImpl clip)
    {
        var shape = (GeometryImpl)clip;
        FlatPath path = shape.Flatten(Transform);
        PixelRect bounds = Normalize(PixelRect.FromRect(path.GetBounds(), 1).Inflated().Intersect(_clip.Bounds));
        CoverageMask mask = CoverageMask.Create(_rasterizer, path, shape.FillRule, bounds);
        _clips.Push(_clip);
        _clip = _clip with { Bounds = bounds, Mask = _clip.Mask is null ? mask : mask.Intersect(_clip.Mask, bounds) };
    }

    public void PopGeometryClip() => PopClip();

    public void PushRenderOptions(RenderOptions renderOptions)
    {
        _options.Push(_renderOptions);
        _renderOptions = renderOptions.MergeWith(_renderOptions);
    }

    public void PopRenderOptions() => _renderOptions = _options.Pop();

    /// <summary>Text always looks the same here: grey smoothing, placed at quarters of a pixel.</summary>
    public void PushTextOptions(TextOptions textOptions)
    {
    }

    public void PopTextOptions()
    {
    }

    private static bool IsAxisAligned(Matrix matrix) =>
        matrix.M12 == 0 && matrix.M21 == 0 && !matrix.ContainsPerspective();

    private static uint ToByte(double opacity) => (uint)Math.Clamp((int)Math.Round(opacity * 255), 0, 255);

    private static PixelRect Normalize(PixelRect rect) =>
        rect.Width <= 0 || rect.Height <= 0 ? new PixelRect(rect.X, rect.Y, 0, 0) : rect;

    /// <summary>A rectangle in device pixels, its edges rounded. The transform must keep it upright.</summary>
    private PixelRect ToPixels(Rect rect)
    {
        Rect device = rect.TransformToAABB(Transform);
        int left = (int)Math.Round(device.X);
        int top = (int)Math.Round(device.Y);
        return new PixelRect(left, top, Math.Max(0, (int)Math.Round(device.Right) - left), Math.Max(0, (int)Math.Round(device.Bottom) - top));
    }

    private Paint? CreatePaint(IBrush? brush, Rect bounds) => Paint.Create(brush, bounds, Transform, _renderOptions.BitmapInterpolationMode);

    private PaintSink CreateSink(Paint paint) => new(_surface, paint, _clip, _scratch);

    /// <summary>Remembers what the display has to update. Drawing into a layer counts when the layer is laid down.</summary>
    private void NotePainted()
    {
        if (_surface.Buffer != _frame || (_painted.Rects.Count == 1 && _painted.Bounds.Contains(_clip.Bounds)))
        {
            return;
        }

        foreach (PixelRect rect in _clip.Region?.Rects ?? [_clip.Bounds])
        {
            _painted.Add(Normalize(rect.Intersect(_clip.Bounds)));
        }
    }

    private void FillRectangle(RoundedRect rect, Paint? paint)
    {
        if (paint is null)
        {
            return;
        }

        if (!rect.IsRounded && IsAxisAligned(Transform))
        {
            Rect device = rect.Rect.TransformToAABB(Transform);
            PixelRect pixels = ToPixels(rect.Rect);
            const double Tolerance = 1.0 / 512;
            if (Math.Abs(device.X - pixels.X) < Tolerance && Math.Abs(device.Y - pixels.Y) < Tolerance
                && Math.Abs(device.Right - pixels.Right) < Tolerance && Math.Abs(device.Bottom - pixels.Bottom) < Tolerance)
            {
                FillPixels(pixels, paint);
                return;
            }
        }

        Fill(PathGeometryImpl.FromRectangle(rect), paint);
    }

    /// <summary>Whole pixels need no rasterizer. Most of a desktop is made of them.</summary>
    private void FillPixels(PixelRect rect, Paint paint)
    {
        PixelRect visible = Normalize(rect.Intersect(_clip.Bounds));
        NotePainted();
        PaintSink sink = CreateSink(paint);
        Span<byte> full = _scratch.Coverage(visible.Width);
        full.Fill(255);
        for (int y = visible.Y; y < visible.Bottom; y++)
        {
            sink.Row(y, visible.X, full);
        }
    }

    private void Fill(GeometryImpl shape, Paint? paint)
    {
        if (paint is not null)
        {
            Fill(shape.Flatten(Transform), shape.FillRule, paint);
        }
    }

    private void Fill(FlatPath path, FillRule fillRule, Paint paint)
    {
        NotePainted();
        PaintSink sink = CreateSink(paint);
        _rasterizer.Fill(path, fillRule, _clip.Bounds, ref sink);
    }

    private void Stroke(GeometryImpl shape, IPen? pen)
    {
        if (pen is { Thickness: > 0 } && CreatePaint(pen.Brush, shape.Bounds.Inflate(pen.Thickness / 2)) is { } paint)
        {
            Fill(shape.GetWidenedGeometry(pen) as GeometryImpl ?? shape, paint);
        }
    }

    private void PushClip(PixelRect device)
    {
        _clips.Push(_clip);
        _clip = _clip with { Bounds = Normalize(device.Intersect(_clip.Bounds)) };
    }
}
