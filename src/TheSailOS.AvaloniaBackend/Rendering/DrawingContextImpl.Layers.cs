using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

internal sealed partial class DrawingContextImpl
{
    public void PushLayer(Rect bounds) => PushLayer(1, null, bounds);

    public void PopLayer() => ComposeLayer();

    public void PushOpacity(double opacity, Rect? bounds) => PushLayer(opacity, null, bounds);

    public void PopOpacity() => ComposeLayer();

    public void PushOpacityMask(IBrush mask, Rect bounds) => PushLayer(1, CreatePaint(mask, bounds) ?? new SolidPaint(0), bounds);

    public void PopOpacityMask() => ComposeLayer();

    public void PushEffect(Rect? clipRect, IEffect effect)
    {
        double scale = Math.Sqrt(Math.Abs(Transform.GetDeterminant()));
        int margin = GetMargin(effect, scale);

        // What lies outside the changed area still shines into it, so it is drawn too.
        PixelRect bounds = _clip.Bounds;
        bounds = new PixelRect(bounds.X - margin, bounds.Y - margin, bounds.Width + (2 * margin), bounds.Height + (2 * margin));
        if (clipRect is { } area)
        {
            bounds = Normalize(bounds.Intersect(PixelRect.FromRect(area.TransformToAABB(Transform), 1).Inflated()));
        }

        _layers.Push(new Layer(_surface, _clip, IsSeparate: true, Effect: effect, EffectScale: scale));
        _clips.Push(_clip);
        _surface = new Surface(BufferPool.Rent(bounds.Width, bounds.Height), bounds.X, bounds.Y);
        _clip = new Clip(bounds, null, null);
    }

    public void PopEffect()
    {
        Surface source = _surface;
        Layer layer = _layers.Pop();
        _surface = layer.Parent;
        _clip = _clips.Pop();

        switch (layer.Effect)
        {
            case IBlurEffect blur:
                BoxBlur.Blur(source.Buffer, GetSigma(blur.Radius) * layer.EffectScale);
                break;

            case IDropShadowEffect shadow:
                DrawDropShadow(source, shadow, layer.EffectScale);
                break;
        }

        FillPixels(source.Bounds, new BufferPaint(source));
        BufferPool.Return(source.Buffer);
    }

    /// <summary>The rule Avalonia's other backends use for effects.</summary>
    private static double GetSigma(double radius) => radius <= 0 ? 0 : (0.288675 * radius) + 0.5;

    private static int GetMargin(IEffect effect, double scale) => effect switch
    {
        IBlurEffect blur => BoxBlur.GetMargin(GetSigma(blur.Radius) * scale),
        IDropShadowEffect shadow => BoxBlur.GetMargin(GetSigma(shadow.BlurRadius) * scale)
            + (int)Math.Ceiling(Math.Max(Math.Abs(shadow.OffsetX), Math.Abs(shadow.OffsetY)) * scale),
        _ => 0,
    };

    private void DrawDropShadow(Surface source, IDropShadowEffect effect, double scale)
    {
        uint color = PixelMath.Premultiply(effect.Color, effect.Opacity);
        PixelBuffer shadow = BufferPool.Rent(source.Buffer.Width, source.Buffer.Height);
        int length = shadow.Width * shadow.Height;
        for (int i = 0; i < length; i++)
        {
            shadow.Pixels[i] = (int)PixelMath.Scale(color, (uint)source.Buffer.Pixels[i] >> 24);
        }

        BoxBlur.Blur(shadow, GetSigma(effect.BlurRadius) * scale);
        int offsetX = (int)Math.Round(effect.OffsetX * scale);
        int offsetY = (int)Math.Round(effect.OffsetY * scale);
        FillPixels(source.Bounds.Translate(new PixelVector(offsetX, offsetY)), new BufferPaint(source with { Buffer = shadow }, offsetX, offsetY));
        BufferPool.Return(shadow);
    }

    /// <summary>Redirects drawing to an empty buffer until <see cref="ComposeLayer"/>. It is no larger than what is drawn into it.</summary>
    private void PushLayer(double opacity, Paint? mask, Rect? area)
    {
        PixelRect bounds = _clip.Bounds;
        if (area is { } known && !Transform.ContainsPerspective())
        {
            bounds = Normalize(bounds.Intersect(PixelRect.FromRect(known.TransformToAABB(Transform), 1).Inflated()));
        }

        _clips.Push(_clip);
        if (opacity >= 1 && mask is null)
        {
            _layers.Push(new Layer(_surface, _clip, IsSeparate: false));
            return;
        }

        _layers.Push(new Layer(_surface, _clip, IsSeparate: true, ToByte(opacity), mask));
        _surface = new Surface(BufferPool.Rent(bounds.Width, bounds.Height), bounds.X, bounds.Y);
        _clip = _clip with { Bounds = bounds };
    }

    private void ComposeLayer()
    {
        Surface source = _surface;
        Layer layer = _layers.Pop();
        _surface = layer.Parent;
        PixelRect bounds = _clip.Bounds;
        if (layer.IsSeparate)
        {
            // The clip was already applied to everything in the layer.
            NotePainted();
            Span<uint> mask = _scratch.Colors(bounds.Width);
            for (int y = bounds.Y; y < bounds.Bottom; y++)
            {
                ReadOnlySpan<uint> from = MemoryMarshal.Cast<int, uint>(source.Buffer.Row(y - source.Y));
                Span<uint> to = MemoryMarshal.Cast<int, uint>(_surface.Buffer.Row(y - _surface.Y)).Slice(bounds.X - _surface.X, bounds.Width);
                layer.Mask?.GetRow(bounds.X, y, mask);
                for (int x = 0; x < to.Length; x++)
                {
                    if (from[x] != 0)
                    {
                        uint opacity = layer.Mask is null ? layer.Opacity : (mask[x] >> 24) * layer.Opacity / 255;
                        to[x] = PixelMath.Over(to[x], PixelMath.Scale(from[x], opacity));
                    }
                }
            }

            BufferPool.Return(source.Buffer);
        }

        _clip = _clips.Pop();
    }

    private void DrawShadows(RoundedRect rect, BoxShadows shadows, bool isInset)
    {
        for (int i = 0; i < shadows.Count; i++)
        {
            BoxShadow shadow = shadows[i];
            if (shadow.IsInset == isInset && shadow != default && shadow.Color.A > 0)
            {
                DrawShadow(rect, shadow);
            }
        }
    }

    private void DrawShadow(RoundedRect rect, BoxShadow shadow)
    {
        double spread = shadow.IsInset ? -shadow.Spread : shadow.Spread;
        RoundedRect cast = rect.Inflate(spread, spread);
        cast = new RoundedRect(
            cast.Rect.Translate(new Vector(shadow.OffsetX, shadow.OffsetY)),
            cast.RadiiTopLeft, cast.RadiiTopRight, cast.RadiiBottomRight, cast.RadiiBottomLeft);

        // CSS calls twice the deviation "blur".
        double sigma = shadow.Blur / 2 * Math.Sqrt(Math.Abs(Transform.GetDeterminant()));
        IRowMask shape = CreateMask(rect, 0);
        IRowMask blurred = CreateMask(cast, sigma);
        PixelRect visible = Normalize((shadow.IsInset ? shape : blurred).Bounds.Intersect(_clip.Bounds));

        NotePainted();
        PaintSink sink = CreateSink(new SolidPaint(PixelMath.Premultiply(shadow.Color, 1)));
        Span<byte> coverage = _scratch.Coverage(visible.Width);
        Span<byte> other = _scratch.Second(visible.Width);
        for (int y = visible.Y; y < visible.Bottom; y++)
        {
            // Outside: the shadow without the shape. Inside: the shape without the light that falls in.
            (shadow.IsInset ? shape : blurred).GetRow(visible.X, y, coverage);
            (shadow.IsInset ? blurred : shape).GetRow(visible.X, y, other);
            for (int i = 0; i < coverage.Length; i++)
            {
                coverage[i] = (byte)(((coverage[i] * (255 - other[i])) + 127) / 255);
            }

            sink.Row(y, visible.X, coverage);
        }
    }

    private IRowMask CreateMask(RoundedRect rect, double sigma)
    {
        if (IsAxisAligned(Transform) && Transform.M11 > 0 && Transform.M22 > 0)
        {
            PixelRect pixels = ToPixels(rect.Rect);
            var scale = new Vector(Transform.M11, Transform.M22);
            var radii = new RoundedRect(
                default, Scale(rect.RadiiTopLeft), Scale(rect.RadiiTopRight), Scale(rect.RadiiBottomRight), Scale(rect.RadiiBottomLeft));
            return pixels.Width <= 0 || pixels.Height <= 0
                ? CoverageMask.CreateEmpty()
                : RoundedMask.Get(pixels.Width, pixels.Height, radii, sigma).At(pixels.X, pixels.Y);

            Vector Scale(Vector radius) => new(radius.X * scale.X, radius.Y * scale.Y);
        }

        FlatPath path = PathGeometryImpl.FromRectangle(rect).Flatten(Transform);
        int margin = BoxBlur.GetMargin(sigma) + 1;
        PixelRect bounds = PixelRect.FromRect(path.GetBounds(), 1);
        bounds = new PixelRect(bounds.X - margin, bounds.Y - margin, bounds.Width + (2 * margin), bounds.Height + (2 * margin));
        CoverageMask mask = CoverageMask.Create(_rasterizer, path, FillRule.NonZero, bounds);
        BoxBlur.Blur(mask.Data, bounds.Width, bounds.Height, sigma);
        return mask;
    }
}
