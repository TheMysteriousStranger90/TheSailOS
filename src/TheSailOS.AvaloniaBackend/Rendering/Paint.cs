using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Where the colour of a pixel comes from. Colours are premultiplied.</summary>
internal abstract class Paint
{
    /// <summary>The colour when it is the same everywhere.</summary>
    public virtual uint? SolidColor => null;

    /// <summary>The colours at the centres of the device pixels from (<paramref name="x"/>, <paramref name="y"/>) to the right.</summary>
    public abstract void GetRow(int x, int y, Span<uint> colors);

    /// <param name="brush">The brush to draw with.</param>
    /// <param name="bounds">The filled area in local coordinates; relative points of the brush refer to it.</param>
    /// <param name="transform">From local coordinates to device pixels.</param>
    /// <param name="interpolation">How images are enlarged and reduced.</param>
    /// <returns><see langword="null"/> when the brush draws nothing.</returns>
    public static Paint? Create(
        IBrush? brush, Rect bounds, Matrix transform, BitmapInterpolationMode interpolation = BitmapInterpolationMode.Unspecified)
    {
        switch (brush)
        {
            case null:
                return null;

            case ISolidColorBrush solid:
                uint color = PixelMath.Premultiply(solid.Color, solid.Opacity);
                return color == 0 ? null : new SolidPaint(color);

            case IGradientBrush { GradientStops.Count: > 0 } gradient:
                Matrix local = GetBrushTransform(gradient, bounds) * transform;
                return local.TryInvert(out Matrix toLocal) ? GradientPaint.Create(gradient, bounds, toLocal) : null;

            case IImageBrush { Source: { } source } image when source.GetBitmap() is BitmapImpl { Buffer: { Width: > 0, Height: > 0 } } bitmap:
                Size size = bitmap.PixelSize.ToSizeWithDpi(bitmap.Dpi);
                return TilePaint.Create(image, bitmap, new Rect(size), bounds, GetBrushTransform(image, bounds) * transform, interpolation);

            case ISceneBrushContent content:
                return CreateScene(content, bounds, transform);

            case ISceneBrush scene:
                using (ISceneBrushContent? content = scene.CreateContent())
                {
                    return content is null ? null : CreateScene(content, bounds, transform);
                }

            default:
                return null;
        }
    }

    /// <summary>Draws the scene once into an image that is as sharp as the place it is shown at.</summary>
    private static TilePaint? CreateScene(ISceneBrushContent content, Rect bounds, Matrix transform)
    {
        const double MaximumSize = 4096;

        Rect scene = content.Rect;
        ITileBrush brush = content.Brush;
        if (scene.Width <= 0 || scene.Height <= 0)
        {
            return null;
        }

        Matrix local = GetBrushTransform(content, bounds) * transform;
        Rect source = brush.SourceRect.ToPixels(scene.Size);
        Rect destination = brush.DestinationRect.ToPixels(bounds);
        if (source.Width <= 0 || source.Height <= 0)
        {
            return null;
        }

        Vector stretch = brush.Stretch.CalculateScaling(destination.Size, source.Size);
        double scaleX = stretch.X * Math.Sqrt((local.M11 * local.M11) + (local.M12 * local.M12));
        double scaleY = stretch.Y * Math.Sqrt((local.M21 * local.M21) + (local.M22 * local.M22));
        int width = (int)Math.Ceiling(Math.Clamp(scene.Width * scaleX, 1, MaximumSize));
        int height = (int)Math.Ceiling(Math.Clamp(scene.Height * scaleY, 1, MaximumSize));

        var image = new BitmapImpl(new PixelSize(width, height), new Vector(96, 96));
        using (IDrawingContextImpl context = image.CreateDrawingContext())
        {
            content.Render(context, Matrix.CreateTranslation(-scene.X, -scene.Y) * Matrix.CreateScale(width / scene.Width, height / scene.Height));
        }

        return TilePaint.Create(brush, image, new Rect(scene.Size), bounds, local, BitmapInterpolationMode.Unspecified, content.Opacity);
    }

    private static Matrix GetBrushTransform(IBrush brush, Rect bounds)
    {
        if (brush.Transform is null)
        {
            return Matrix.Identity;
        }

        Point origin = brush.TransformOrigin.ToPixels(bounds);
        return Matrix.CreateTranslation(-origin.X, -origin.Y) * brush.Transform.Value * Matrix.CreateTranslation(origin.X, origin.Y);
    }
}
