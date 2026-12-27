using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using TheSailOS.AvaloniaBackend.Drawing;

namespace TheSailOS.AvaloniaBackend.Rendering;

/// <summary>A geometry of lines and cubic curves. Immutable: only <see cref="Builder"/> writes the commands.</summary>
internal sealed class PathGeometryImpl : GeometryImpl
{
    private readonly List<Command> _commands;

    private PathGeometryImpl(List<Command> commands, FillRule fillRule)
    {
        _commands = commands;
        FillRule = fillRule;
    }

    private enum CommandKind
    {
        Begin,
        Line,
        Cubic,
        End,
    }

    public override FillRule FillRule { get; }

    public static PathGeometryImpl FromLine(Point from, Point to)
    {
        using var builder = new Builder();
        builder.BeginFigure(from);
        builder.LineTo(to);
        builder.EndFigure(isClosed: false);
        return builder.ToPath();
    }

    public static PathGeometryImpl FromRectangle(RoundedRect rectangle)
    {
        using var builder = new Builder();
        builder.AddRoundedRectangle(rectangle);
        return builder.ToPath();
    }

    public static PathGeometryImpl FromEllipse(Rect rect) =>
        FromRectangle(new RoundedRect(rect, rect.Width / 2, rect.Height / 2));

    public override void AppendTo(FlatPath target, Matrix transform)
    {
        foreach (Command command in _commands)
        {
            switch (command.Kind)
            {
                case CommandKind.Begin:
                    target.Begin(command.End.Transform(transform), command.Flag);
                    break;
                case CommandKind.Line:
                    target.LineTo(command.End.Transform(transform));
                    break;
                case CommandKind.Cubic:
                    target.CubicTo(
                        command.Control1.Transform(transform),
                        command.Control2.Transform(transform),
                        command.End.Transform(transform));
                    break;
                case CommandKind.End:
                    target.End(command.Flag);
                    break;
            }
        }
    }

    /// <param name="Flag">For Begin: the figure is filled. For End: the figure is closed.</param>
    private readonly record struct Command(CommandKind Kind, Point End, Point Control1 = default, Point Control2 = default, bool Flag = false);

    internal sealed class Builder : IStreamGeometryBuilder
    {
        /// <summary>Distance of the control points that makes a cubic curve follow a quarter circle.</summary>
        private const double Kappa = 0.5522847498;

        private readonly List<Command> _commands = [];
        private FillRule _fillRule = FillRule.EvenOdd;
        private Point _current;
        private bool _isOpen;

        public void SetFillRule(FillRule fillRule) => _fillRule = fillRule;

        public void BeginFigure(Point startPoint, bool isFilled = true)
        {
            EndOpenFigure();
            _commands.Add(new Command(CommandKind.Begin, startPoint, Flag: isFilled));
            _current = startPoint;
            _isOpen = true;
        }

        public void LineTo(Point point, bool isStroked = true)
        {
            _commands.Add(new Command(CommandKind.Line, point));
            _current = point;
        }

        public void CubicBezierTo(Point controlPoint1, Point controlPoint2, Point endPoint, bool isStroked = true)
        {
            _commands.Add(new Command(CommandKind.Cubic, endPoint, controlPoint1, controlPoint2));
            _current = endPoint;
        }

        public void QuadraticBezierTo(Point controlPoint, Point endPoint, bool isStroked = true) =>
            CubicBezierTo(
                _current + ((controlPoint - _current) * (2.0 / 3)),
                endPoint + ((controlPoint - endPoint) * (2.0 / 3)),
                endPoint);

        /// <summary>Converts the arc from the end point form of SVG to its centre, then to cubic curves.</summary>
        public void ArcTo(Point point, Size size, double rotationAngle, bool isLargeArc, SweepDirection sweepDirection, bool isStroked = true)
        {
            Point from = _current;
            double radiusX = Math.Abs(size.Width);
            double radiusY = Math.Abs(size.Height);
            if (radiusX < 1e-9 || radiusY < 1e-9 || Point.Distance(from, point) < 1e-9)
            {
                LineTo(point);
                return;
            }

            (double sin, double cos) = Math.SinCos(rotationAngle * Math.PI / 180);
            Vector half = (from - point) / 2;
            double x = ((cos * half.X) + (sin * half.Y)) / radiusX;
            double y = ((cos * half.Y) - (sin * half.X)) / radiusY;

            // Radii too small to reach the end point grow until they do.
            double distance = (x * x) + (y * y);
            if (distance > 1)
            {
                double growth = Math.Sqrt(distance);
                radiusX *= growth;
                radiusY *= growth;
                x /= growth;
                y /= growth;
                distance = 1;
            }

            double offset = Math.Sqrt(Math.Max(0, (1 - distance) / distance));
            if (isLargeArc == (sweepDirection == SweepDirection.Clockwise))
            {
                offset = -offset;
            }

            // On the unit circle: the centre, then the angles of both ends around it.
            double centerX = offset * y;
            double centerY = -offset * x;
            double start = Math.Atan2(y - centerY, x - centerX);
            double sweep = Math.Atan2(-y - centerY, -x - centerX) - start;
            if (sweepDirection == SweepDirection.Clockwise && sweep < 0)
            {
                sweep += Math.Tau;
            }
            else if (sweepDirection == SweepDirection.CounterClockwise && sweep > 0)
            {
                sweep -= Math.Tau;
            }

            var middle = new Point((from.X + point.X) / 2, (from.Y + point.Y) / 2);
            int parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
            double step = sweep / parts;
            double handle = 4.0 / 3 * Math.Tan(step / 4);

            for (int i = 0; i < parts; i++)
            {
                (double sin1, double cos1) = Math.SinCos(start + (i * step));
                (double sin2, double cos2) = Math.SinCos(start + ((i + 1) * step));
                CubicBezierTo(
                    Map(cos1 - (handle * sin1), sin1 + (handle * cos1)),
                    Map(cos2 + (handle * sin2), sin2 - (handle * cos2)),
                    i == parts - 1 ? point : Map(cos2, sin2));
            }

            Point Map(double unitX, double unitY)
            {
                double scaledX = (centerX + unitX) * radiusX;
                double scaledY = (centerY + unitY) * radiusY;
                return new Point(middle.X + (cos * scaledX) - (sin * scaledY), middle.Y + (sin * scaledX) + (cos * scaledY));
            }
        }

        public void EndFigure(bool isClosed)
        {
            _commands.Add(new Command(CommandKind.End, default, Flag: isClosed));
            _isOpen = false;
        }

        public void AddRoundedRectangle(RoundedRect rectangle)
        {
            Rect rect = rectangle.Rect;
            if (!rectangle.IsRounded)
            {
                BeginFigure(rect.TopLeft);
                LineTo(rect.TopRight);
                LineTo(rect.BottomRight);
                LineTo(rect.BottomLeft);
                EndFigure(isClosed: true);
                return;
            }

            // Radii that do not fit are shrunk together, as CSS does it.
            double fit = Math.Min(1, Math.Min(
                Math.Min(Fit(rect.Width, rectangle.RadiiTopLeft.X, rectangle.RadiiTopRight.X), Fit(rect.Width, rectangle.RadiiBottomLeft.X, rectangle.RadiiBottomRight.X)),
                Math.Min(Fit(rect.Height, rectangle.RadiiTopLeft.Y, rectangle.RadiiBottomLeft.Y), Fit(rect.Height, rectangle.RadiiTopRight.Y, rectangle.RadiiBottomRight.Y))));
            Vector topLeft = rectangle.RadiiTopLeft * fit;
            Vector topRight = rectangle.RadiiTopRight * fit;
            Vector bottomRight = rectangle.RadiiBottomRight * fit;
            Vector bottomLeft = rectangle.RadiiBottomLeft * fit;

            BeginFigure(new Point(rect.X + topLeft.X, rect.Y));
            LineTo(new Point(rect.Right - topRight.X, rect.Y));
            Corner(rect.TopRight, new Vector(-topRight.X, 0), new Vector(0, topRight.Y));
            LineTo(new Point(rect.Right, rect.Bottom - bottomRight.Y));
            Corner(rect.BottomRight, new Vector(0, -bottomRight.Y), new Vector(-bottomRight.X, 0));
            LineTo(new Point(rect.X + bottomLeft.X, rect.Bottom));
            Corner(rect.BottomLeft, new Vector(bottomLeft.X, 0), new Vector(0, -bottomLeft.Y));
            LineTo(new Point(rect.X, rect.Y + topLeft.Y));
            Corner(rect.TopLeft, new Vector(0, topLeft.Y), new Vector(topLeft.X, 0));
            EndFigure(isClosed: true);

            static double Fit(double length, double first, double second) =>
                first + second > 0 ? length / (first + second) : 1;

            void Corner(Point corner, Vector toStart, Vector toEnd)
            {
                if (toStart != default || toEnd != default)
                {
                    CubicBezierTo(corner + (toStart * (1 - Kappa)), corner + (toEnd * (1 - Kappa)), corner + toEnd);
                }
            }
        }

        public IGeometryImpl ToGeometry() => ToPath();

        public PathGeometryImpl ToPath()
        {
            EndOpenFigure();
            return new PathGeometryImpl([.. _commands], _fillRule);
        }

        public void Dispose()
        {
        }

        private void EndOpenFigure()
        {
            if (_isOpen)
            {
                EndFigure(isClosed: false);
            }
        }
    }
}
