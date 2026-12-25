using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Where the colour of a pixel comes from. Colours are premultiplied.</summary>
internal abstract class Paint
{
    /// <summary>The colour when it is the same everywhere.</summary>
    public virtual uint? SolidColor => null;

    /// <summary>The colour at the centre of a device pixel.</summary>
    public abstract uint ColorAt(int x, int y);

    /// <param name="brush">The brush to draw with.</param>
    /// <param name="bounds">The filled area in local coordinates; relative points of the brush refer to it.</param>
    /// <param name="transform">From local coordinates to device pixels.</param>
    /// <returns><see langword="null"/> when the brush draws nothing or is not supported yet.</returns>
    public static Paint? Create(IBrush? brush, Rect bounds, Matrix transform)
    {
        switch (brush)
        {
            case null:
                return null;

            case ISolidColorBrush solid:
                uint color = PixelMath.Premultiply(solid.Color, solid.Opacity);
                return color == 0 ? null : new SolidPaint(color);

            case IGradientBrush { GradientStops.Count: > 0 } gradient:
                Matrix local = BrushTransform(gradient, bounds) * transform;
                return local.TryInvert(out Matrix toLocal) ? GradientPaint.Create(gradient, bounds, toLocal) : null;

            default:
                return null;
        }
    }

    private static Matrix BrushTransform(IBrush brush, Rect bounds)
    {
        if (brush.Transform is null)
        {
            return Matrix.Identity;
        }

        Point origin = brush.TransformOrigin.ToPixels(bounds);
        return Matrix.CreateTranslation(-origin.X, -origin.Y) * brush.Transform.Value * Matrix.CreateTranslation(origin.X, origin.Y);
    }
}
