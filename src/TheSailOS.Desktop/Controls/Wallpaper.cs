using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;

namespace TheSailOS.Desktop.Controls;

/// <summary>
/// Sails over calm water. They are drawn once into an image, because every window that moves uncovers a part of
/// them, and copying pixels is much cheaper than drawing curves. The image is made only once, because it takes
/// several megabytes in one piece, which a kernel that has run for a while may not find again.
/// </summary>
public sealed class Wallpaper : Control
{
    private static readonly Size s_design = new(1280, 800);
    private static readonly Geometry s_mainSail = Geometry.Parse("M905 70C880 260 800 430 640 560H905z");
    private static readonly Geometry s_frontSail = Geometry.Parse("M930 150c90 110 150 250 175 410H930z");

    /// <summary>Wider than the design, for screens of another shape.</summary>
    private static readonly Geometry s_water = Geometry.Parse(
        "M-960 610c160-24 320 24 480 0s320-24 480 0 320 24 480 0 320-24 480 0 320 24 480 0 320-24 480 0 320 24 480 0v900H-960z");

    private RenderTargetBitmap? _image;
    private double _imageScaling;
    private ThemeVariant? _imageTheme;

    public Wallpaper() => ActualThemeVariantChanged += (_, _) => InvalidateArrange();

    public override void Render(DrawingContext context)
    {
        if (_image is { } image)
        {
            context.DrawImage(image, new Rect(Bounds.Size));
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        PixelSize size = PixelSize.FromSize(finalSize, scaling);
        if (size.Width > 0 && size.Height > 0
            && (_image?.PixelSize != size || _imageScaling != scaling || _imageTheme != ActualThemeVariant))
        {
            _imageScaling = scaling;
            _imageTheme = ActualThemeVariant;
            _image = Draw(_image, size, finalSize, scaling);
            InvalidateVisual();
        }

        return finalSize;
    }

    private RenderTargetBitmap Draw(RenderTargetBitmap? old, PixelSize pixels, Size size, double scaling)
    {
        RenderTargetBitmap image = old?.PixelSize == pixels ? old : new RenderTargetBitmap(pixels);
        using DrawingContext context = image.CreateDrawingContext();
        using DrawingContext.PushedState scaled = context.PushTransform(Matrix.CreateScale(scaling, scaling));
        var sky = new LinearGradientBrush
        {
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = [new GradientStop(GetColor("Sail.SkyStart"), 0), new GradientStop(GetColor("Sail.SkyEnd"), 1)],
        };
        context.FillRectangle(sky, new Rect(size));

        // The picture fills the screen and keeps its shape; the water stays at the bottom.
        double scale = Math.Max(size.Width / s_design.Width, size.Height / s_design.Height);
        Matrix place = Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((size.Width - (s_design.Width * scale)) / 2, size.Height - (s_design.Height * scale));
        using (context.PushTransform(place))
        {
            Color canvas = GetColor("Sail.Canvas");
            context.DrawGeometry(new SolidColorBrush(canvas, 0.34), null, s_mainSail);
            context.DrawGeometry(new SolidColorBrush(canvas, 0.22), null, s_frontSail);
            context.DrawGeometry(new SolidColorBrush(GetColor("Sail.Water")), null, s_water);
        }

        return image;
    }

    private Color GetColor(string key) =>
        this.TryFindResource(key, ActualThemeVariant, out object? value) && value is Color color ? color : Colors.Black;
}
