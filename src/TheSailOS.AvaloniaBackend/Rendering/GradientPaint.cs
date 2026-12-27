using Avalonia;
using Avalonia.Media;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>Linear, radial and conic gradients, read from a table of 256 precomputed colours.</summary>
internal sealed class GradientPaint : Paint
{
    private readonly uint[] _colors = new uint[256];
    private readonly Matrix _toLocal;
    private readonly GradientSpreadMethod _spread;
    private readonly Func<double, double, double> _position;

    private GradientPaint(IGradientBrush brush, Matrix toLocal, Func<double, double, double> position)
    {
        _toLocal = toLocal;
        _spread = brush.SpreadMethod;
        _position = position;

        IGradientStop[] stops = [.. brush.GradientStops.OrderBy(stop => stop.Offset)];
        for (int i = 0; i < _colors.Length; i++)
        {
            _colors[i] = PixelMath.Premultiply(ColorAt(stops, i / 255.0), brush.Opacity);
        }
    }

    public static GradientPaint? Create(IGradientBrush brush, Rect bounds, Matrix toLocal) => brush switch
    {
        ILinearGradientBrush linear => new GradientPaint(brush, toLocal, CreateLinear(linear, bounds)),
        IRadialGradientBrush radial => new GradientPaint(brush, toLocal, CreateRadial(radial, bounds)),
        IConicGradientBrush conic => new GradientPaint(brush, toLocal, CreateConic(conic, bounds)),
        _ => null,
    };

    public override void GetRow(int x, int y, Span<uint> colors)
    {
        Point start = new Point(x + 0.5, y + 0.5).Transform(_toLocal);
        for (int i = 0; i < colors.Length; i++)
        {
            double position = _position(start.X + (i * _toLocal.M11), start.Y + (i * _toLocal.M12));
            position = _spread switch
            {
                GradientSpreadMethod.Repeat => position - Math.Floor(position),
                GradientSpreadMethod.Reflect => 1 - Math.Abs(1 - (position - (2 * Math.Floor(position / 2)))),
                _ => Math.Clamp(position, 0, 1),
            };
            colors[i] = _colors[(int)((position * 255) + 0.5)];
        }
    }

    private static Func<double, double, double> CreateLinear(ILinearGradientBrush brush, Rect bounds)
    {
        Point start = brush.StartPoint.ToPixels(bounds);
        Vector axis = brush.EndPoint.ToPixels(bounds) - start;
        double lengthSquared = Math.Max(1e-9, (axis.X * axis.X) + (axis.Y * axis.Y));
        return (x, y) => (((x - start.X) * axis.X) + ((y - start.Y) * axis.Y)) / lengthSquared;
    }

    /// <summary>The first colour is at the origin of the gradient, the last one on the ellipse around its centre.</summary>
    private static Func<double, double, double> CreateRadial(IRadialGradientBrush brush, Rect bounds)
    {
        Point center = brush.Center.ToPixels(bounds);
        double radiusX = Math.Max(1e-9, brush.RadiusX.ToValue(bounds.Width));
        double radiusY = Math.Max(1e-9, brush.RadiusY.ToValue(bounds.Height));
        Point focus = brush.GradientOrigin.ToPixels(bounds);
        double focusX = (focus.X - center.X) / radiusX;
        double focusY = (focus.Y - center.Y) / radiusY;
        double distance = Math.Sqrt((focusX * focusX) + (focusY * focusY));
        if (distance < 1e-6)
        {
            return (x, y) =>
            {
                double unitX = (x - center.X) / radiusX;
                double unitY = (y - center.Y) / radiusY;
                return Math.Sqrt((unitX * unitX) + (unitY * unitY));
            };
        }

        // An origin outside of the ellipse is moved onto it.
        const double MaximumDistance = 0.99;
        if (distance > MaximumDistance)
        {
            focusX *= MaximumDistance / distance;
            focusY *= MaximumDistance / distance;
        }

        double inside = 1 - (focusX * focusX) - (focusY * focusY);
        return (x, y) =>
        {
            // The ray from the origin through the point meets the unit circle at 1 / position.
            double rayX = ((x - center.X) / radiusX) - focusX;
            double rayY = ((y - center.Y) / radiusY) - focusY;
            double squared = (rayX * rayX) + (rayY * rayY);
            double along = (rayX * focusX) + (rayY * focusY);
            return (along + Math.Sqrt((along * along) + (squared * inside))) / inside;
        };
    }

    private static Func<double, double, double> CreateConic(IConicGradientBrush brush, Rect bounds)
    {
        Point center = brush.Center.ToPixels(bounds);
        double angle = brush.Angle;
        return (x, y) =>
        {
            // Zero is at the top and the angle grows clockwise.
            double turn = ((Math.Atan2(x - center.X, center.Y - y) * 180 / Math.PI) - angle) / 360;
            return turn - Math.Floor(turn);
        };
    }

    private static Color ColorAt(IGradientStop[] stops, double position)
    {
        if (position <= stops[0].Offset)
        {
            return stops[0].Color;
        }

        for (int i = 1; i < stops.Length; i++)
        {
            if (position > stops[i].Offset)
            {
                continue;
            }

            double range = stops[i].Offset - stops[i - 1].Offset;
            double t = range <= 0 ? 1 : (position - stops[i - 1].Offset) / range;
            Color from = stops[i - 1].Color;
            Color to = stops[i].Color;
            return Color.FromArgb(Mix(from.A, to.A), Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));

            byte Mix(byte a, byte b) => (byte)Math.Round(a + ((b - a) * t));
        }

        return stops[^1].Color;
    }
}
