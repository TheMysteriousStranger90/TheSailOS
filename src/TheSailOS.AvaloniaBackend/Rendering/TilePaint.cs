using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>An image or a drawn scene as a brush: stretched, aligned and repeated.</summary>
internal sealed class TilePaint : Paint
{
    private readonly BitmapSampler _sampler;
    private readonly Matrix _toLocal;
    private readonly TileMode _tileMode;
    private readonly Rect _destination;
    private readonly Rect _source;
    private readonly Vector _toSource;
    private readonly Vector _offset;
    private readonly Vector _toPixels;
    private readonly uint _opacity;

    private TilePaint(
        ITileBrush brush, IPixelSource image, Rect content, Rect destination, Rect source, Matrix toLocal, BitmapInterpolationMode interpolation, double opacity)
    {
        Vector scale = brush.Stretch.CalculateScaling(destination.Size, source.Size);
        _toLocal = toLocal;
        _tileMode = brush.TileMode;
        _destination = destination;
        _source = source;
        _toSource = new Vector(1 / scale.X, 1 / scale.Y);
        _toPixels = new Vector(image.Buffer.Width / content.Width, image.Buffer.Height / content.Height);
        _offset = new Vector(
            Align((int)brush.AlignmentX, destination.Width - (source.Width * scale.X)),
            Align((int)brush.AlignmentY, destination.Height - (source.Height * scale.Y)));
        _opacity = (uint)Math.Clamp((int)Math.Round(opacity * 255), 0, 255);
        double step = Math.Sqrt(Math.Abs(toLocal.GetDeterminant() * _toSource.X * _toSource.Y * _toPixels.X * _toPixels.Y));
        _sampler = new BitmapSampler(image, step, interpolation);

        // Left and top are 0, the centre is 1, right and bottom are 2.
        static double Align(int alignment, double space) => alignment * space / 2;
    }

    /// <param name="brush">How to place the tiles.</param>
    /// <param name="image">The pixels of the content.</param>
    /// <param name="content">The size of the content in its own units.</param>
    /// <param name="bounds">The filled area.</param>
    /// <param name="local">From local coordinates to device pixels.</param>
    /// <param name="interpolation">Whether pixels are blended.</param>
    /// <param name="opacity">Used instead of the opacity of the brush.</param>
    public static TilePaint? Create(
        ITileBrush brush, IPixelSource image, Rect content, Rect bounds, Matrix local, BitmapInterpolationMode interpolation, double? opacity = null)
    {
        Rect source = brush.SourceRect.ToPixels(content.Size);
        Rect destination = brush.DestinationRect.ToPixels(bounds);
        return source.Width > 0 && source.Height > 0 && destination.Width > 0 && destination.Height > 0 && local.TryInvert(out Matrix toLocal)
            ? new TilePaint(brush, image, content, destination, source, toLocal, interpolation, opacity ?? brush.Opacity)
            : null;
    }

    public override void GetRow(int x, int y, Span<uint> colors)
    {
        Point start = new Point(x + 0.5, y + 0.5).Transform(_toLocal);
        for (int i = 0; i < colors.Length; i++)
        {
            double localX = start.X + (i * _toLocal.M11) - _destination.X;
            double localY = start.Y + (i * _toLocal.M12) - _destination.Y;
            colors[i] = PixelMath.Scale(ColorAt(localX, localY), _opacity);
        }
    }

    private uint ColorAt(double x, double y)
    {
        if (_tileMode == TileMode.None)
        {
            if (x < 0 || y < 0 || x >= _destination.Width || y >= _destination.Height)
            {
                return 0;
            }
        }
        else
        {
            x = Wrap(x, _destination.Width, _tileMode is TileMode.FlipX or TileMode.FlipXY);
            y = Wrap(y, _destination.Height, _tileMode is TileMode.FlipY or TileMode.FlipXY);
        }

        double sourceX = (x - _offset.X) * _toSource.X;
        double sourceY = (y - _offset.Y) * _toSource.Y;
        return sourceX < 0 || sourceY < 0 || sourceX >= _source.Width || sourceY >= _source.Height
            ? 0
            : _sampler.Sample((_source.X + sourceX) * _toPixels.X, (_source.Y + sourceY) * _toPixels.Y);
    }

    private static double Wrap(double position, double length, bool isFlipped)
    {
        double tile = Math.Floor(position / length);
        double inside = position - (tile * length);
        return isFlipped && ((long)tile & 1) != 0 ? length - inside : inside;
    }
}
