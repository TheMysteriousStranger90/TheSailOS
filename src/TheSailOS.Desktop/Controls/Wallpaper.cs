using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using TheSailOS.Core.Preferences;
using TheSailOS.Desktop.Theme;

namespace TheSailOS.Desktop.Controls;

/// <summary>
/// The picture behind everything. It is drawn once into an image, because every window that moves uncovers a part of
/// it, and copying pixels is much cheaper than drawing curves. The image is made only once, because it takes
/// several megabytes in one piece, which a kernel that has run for a while may not find again.
/// </summary>
public sealed class Wallpaper : Control
{
    public static readonly StyledProperty<Backdrop?> BackdropProperty = AvaloniaProperty.Register<Wallpaper, Backdrop?>(nameof(Backdrop));

    private static readonly Size s_design = new(1280, 800);
    private static readonly Geometry s_mainSail = Geometry.Parse("M905 70C880 260 800 430 640 560H905z");
    private static readonly Geometry s_frontSail = Geometry.Parse("M930 150c90 110 150 250 175 410H930z");

    /// <summary>Wider than the design, for screens of another shape.</summary>
    private static readonly Geometry s_water = Geometry.Parse(
        "M-960 610c160-24 320 24 480 0s320-24 480 0 320 24 480 0 320-24 480 0 320 24 480 0 320-24 480 0 320 24 480 0v900H-960z");

    private static readonly Geometry s_swell = Geometry.Parse(
        "M-960 300c160-70 320 70 480 0s320-70 480 0 320 70 480 0 320-70 480 0 320 70 480 0 320-70 480 0 320 70 480 0v1200H-960z");

    private RenderTargetBitmap? _image;
    private double _imageScaling;
    private Backdrop? _drawn;

    static Wallpaper() => AffectsArrange<Wallpaper>(BackdropProperty);

    public Backdrop? Backdrop
    {
        get => GetValue(BackdropProperty);
        set => SetValue(BackdropProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_image is { } image)
        {
            context.DrawImage(image, new Rect(Bounds.Size));
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        PixelSize size = PixelSize.FromSize(finalSize, scaling);
        if (Backdrop is { } backdrop && size.Width > 0 && size.Height > 0
            && (_image?.PixelSize != size || _imageScaling != scaling || _drawn != backdrop))
        {
            _imageScaling = scaling;
            _drawn = backdrop;
            _image = Draw(backdrop, _image, size, finalSize, scaling);
            InvalidateVisual();
        }

        return finalSize;
    }

    private RenderTargetBitmap Draw(Backdrop backdrop, RenderTargetBitmap? old, PixelSize pixels, Size size, double scaling)
    {
        RenderTargetBitmap image = old?.PixelSize == pixels ? old : new RenderTargetBitmap(pixels);
        using DrawingContext context = image.CreateDrawingContext();
        using DrawingContext.PushedState scaled = context.PushTransform(Matrix.CreateScale(scaling, scaling));
        var colors = new Palette(this, ThemePalette.Get(backdrop.Theme, backdrop.Accent));
        var sky = new LinearGradientBrush
        {
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops = [new GradientStop(colors["Sail.SkyStart"], 0), new GradientStop(colors["Sail.SkyEnd"], 1)],
        };
        context.FillRectangle(sky, new Rect(size));

        if (backdrop is { Scene: WallpaperScene.Picture, Picture: { } picture })
        {
            // It fills the screen and keeps its shape; what does not fit is cut off on both sides.
            double fill = Math.Max(size.Width / picture.Size.Width, size.Height / picture.Size.Height);
            context.DrawImage(picture, new Rect(size).CenterRect(new Rect(picture.Size * fill)));
            return image;
        }

        // The scene does the same, but the water stays at the bottom.
        double scale = Math.Max(size.Width / s_design.Width, size.Height / s_design.Height);
        Matrix place = Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((size.Width - (s_design.Width * scale)) / 2, size.Height - (s_design.Height * scale));
        using (context.PushTransform(place))
        {
            DrawScene(context, backdrop.Scene, colors["Sail.Canvas"], colors["Sail.Water"]);
        }

        return image;
    }

    private static void DrawScene(DrawingContext context, WallpaperScene scene, Color canvas, Color water)
    {
        switch (scene)
        {
            case WallpaperScene.Sails:
                context.DrawGeometry(new SolidColorBrush(canvas, 0.34), null, s_mainSail);
                context.DrawGeometry(new SolidColorBrush(canvas, 0.22), null, s_frontSail);
                context.DrawGeometry(new SolidColorBrush(water), null, s_water);
                break;

            case WallpaperScene.Waves:
                for (int i = 0; i < 4; i++)
                {
                    using (context.PushTransform(Matrix.CreateTranslation(-190 * i, 95 * i)))
                    {
                        context.DrawGeometry(new SolidColorBrush(canvas, 0.13 + (0.05 * i)), null, s_swell);
                    }
                }

                break;

            case WallpaperScene.Moon:
                context.DrawEllipse(new SolidColorBrush(canvas, 0.16), null, new Point(905, 300), 190, 190);
                context.DrawEllipse(new SolidColorBrush(canvas, 0.5), null, new Point(905, 300), 130, 130);
                context.DrawGeometry(new SolidColorBrush(water), null, s_water);

                // The light on the water, narrower towards the horizon.
                for (int i = 0; i < 5; i++)
                {
                    double width = 90 + (46 * i);
                    context.DrawRectangle(new SolidColorBrush(canvas, 0.42 - (0.06 * i)), null, new Rect(905 - (width / 2), 640 + (30 * i), width, 6), 3, 3);
                }

                break;
        }
    }

    /// <summary>The colours of a theme that need not be the one on the screen: the settings show samples.</summary>
    private readonly struct Palette(Wallpaper owner, ThemePalette palette)
    {
        public Color this[string key] =>
            palette.Colors.TryGetValue(key, out Color own) ? own
            : owner.TryFindResource(key, palette.IsDark ? ThemeVariant.Dark : ThemeVariant.Light, out object? value) && value is Color color ? color
            : Colors.Black;
    }
}
