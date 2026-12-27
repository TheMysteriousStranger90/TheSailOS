using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TheSailOS.Core.Applications.Drawing;

namespace TheSailOS.Desktop.Apps.Paint;

/// <summary>Shows a <see cref="Core.Applications.Drawing.Picture"/> and passes the mouse on to it.</summary>
public sealed class PaintSurface : Control
{
    public static readonly StyledProperty<PaintViewModel?> OwnerProperty = AvaloniaProperty.Register<PaintSurface, PaintViewModel?>(nameof(Owner));

    public static readonly StyledProperty<int> ZoomProperty = AvaloniaProperty.Register<PaintSurface, int>(nameof(Zoom), 1);

    private WriteableBitmap? _bitmap;

    static PaintSurface()
    {
        AffectsRender<PaintSurface>(ZoomProperty);
        AffectsMeasure<PaintSurface>(ZoomProperty);
    }

    public PaintSurface()
    {
        Cursor = new Cursor(StandardCursorType.Cross);
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
    }

    public PaintViewModel? Owner
    {
        get => GetValue(OwnerProperty);
        set => SetValue(OwnerProperty, value);
    }

    public int Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (_bitmap is not null)
        {
            context.DrawImage(_bitmap, new Rect(_bitmap.Size), new Rect(_bitmap.Size * Zoom));
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        Owner is { Picture: var picture } ? new Size(picture.Width * Zoom, picture.Height * Zoom) : default;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OwnerProperty)
        {
            (PaintViewModel? old, PaintViewModel? current) = change.GetOldAndNewValue<PaintViewModel?>();
            if (old is not null)
            {
                old.Painted -= Show;
            }

            if (current is not null)
            {
                current.Painted += Show;
            }

            Show(default);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Pointer.Capture(this);
            (int x, int y) = GetPixel(e);
            Owner?.Press(x, y);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
        {
            (int x, int y) = GetPixel(e);
            Owner?.Move(x, y);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        if (e.Pointer.Captured == this)
        {
            e.Pointer.Capture(null);
            Owner?.Release();
        }
    }

    private (int X, int Y) GetPixel(PointerEventArgs args)
    {
        Point position = args.GetPosition(this);
        return ((int)Math.Floor(position.X / Zoom), (int)Math.Floor(position.Y / Zoom));
    }

    /// <param name="area">What has changed, or an empty area for another picture.</param>
    private void Show(PixelArea area)
    {
        if (Owner is not { Picture: var picture })
        {
            return;
        }

        if (area.IsEmpty)
        {
            if (_bitmap?.PixelSize != new PixelSize(picture.Width, picture.Height))
            {
                _bitmap?.Dispose();
                _bitmap = PictureFile.CreateBitmap(picture.Width, picture.Height);
                InvalidateMeasure();
            }

            area = new PixelArea(0, 0, picture.Width, picture.Height);
        }

        PictureFile.Copy(picture.Pixels, picture.Width, area, _bitmap!);
        InvalidateVisual();
    }
}
