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
    private readonly Func<Point, double> _position;

    private GradientPaint(IGradientBrush brush, Matrix toLocal, Func<Point, double> position)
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

    public static GradientPaint? Create(IGradientBrush brush, Rect bounds, Matrix toLocal)
    {
        switch (brush)
        {
            case ILinearGradientBrush linear:
            {
                Point start = linear.StartPoint.ToPixels(bounds);
                Vector axis = linear.EndPoint.ToPixels(bounds) - start;
                double lengthSquared = Math.Max(1e-9, (axis.X * axis.X) + (axis.Y * axis.Y));
                return new GradientPaint(brush, toLocal, point =>
                    (((point.X - start.X) * axis.X) + ((point.Y - start.Y) * axis.Y)) / lengthSquared);
            }

            case IRadialGradientBrush radial:
            {
                Point center = radial.Center.ToPixels(bounds);
                double radiusX = Math.Max(1e-9, radial.RadiusX.ToValue(bounds.Width));
                double radiusY = Math.Max(1e-9, radial.RadiusY.ToValue(bounds.Height));
                return new GradientPaint(brush, toLocal, point =>
                    Math.Sqrt(Square((point.X - center.X) / radiusX) + Square((point.Y - center.Y) / radiusY)));
            }

            case IConicGradientBrush conic:
            {
                Point center = conic.Center.ToPixels(bounds);
                return new GradientPaint(brush, toLocal, point =>
                {
                    // Zero is at the top and the angle grows clockwise.
                    double turn = ((Math.Atan2(point.X - center.X, center.Y - point.Y) * 180 / Math.PI) - conic.Angle) / 360;
                    return turn - Math.Floor(turn);
                });
            }

            default:
                return null;
        }

        static double Square(double value) => value * value;
    }

    public override uint ColorAt(int x, int y)
    {
        double position = _position(new Point(x + 0.5, y + 0.5).Transform(_toLocal));
        position = _spread switch
        {
            GradientSpreadMethod.Repeat => position - Math.Floor(position),
            GradientSpreadMethod.Reflect => 1 - Math.Abs(1 - (position - (2 * Math.Floor(position / 2)))),
            _ => Math.Clamp(position, 0, 1),
        };
        return _colors[(int)(position * 255)];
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
