using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TheSailOS.Desktop.Controls;

/// <summary>The course of a value over time: a line with the area below it filled. The newest value is at the right.</summary>
public sealed class HistoryGraph : Control
{
    /// <summary>Values from 0 to 100, the oldest first.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<HistoryGraph, IReadOnlyList<double>?>(nameof(Values));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<HistoryGraph, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> GridProperty = AvaloniaProperty.Register<HistoryGraph, IBrush?>(nameof(Grid));

    /// <summary>How many values the whole width has room for.</summary>
    public const int Capacity = 60;

    static HistoryGraph() => AffectsRender<HistoryGraph>(ValuesProperty, StrokeProperty, GridProperty);

    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? Grid
    {
        get => GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        (double width, double height) = (Bounds.Width, Bounds.Height);
        if (Grid is { } grid)
        {
            for (int i = 0; i <= 4; i++)
            {
                double y = Math.Round(i * (height - 1) / 4);
                context.FillRectangle(grid, new Rect(0, y, width, 1));
            }
        }

        if (Values is not { Count: > 1 } values || Stroke is not { } stroke)
        {
            return;
        }

        double step = width / (Capacity - 1);
        double left = width - ((values.Count - 1) * step);
        var line = new StreamGeometry();
        var area = new StreamGeometry();
        using (StreamGeometryContext lineContext = line.Open())
        using (StreamGeometryContext areaContext = area.Open())
        {
            lineContext.BeginFigure(PointAt(0), isFilled: false);
            areaContext.BeginFigure(new Point(left, height), isFilled: true);
            areaContext.LineTo(PointAt(0));
            for (int i = 1; i < values.Count; i++)
            {
                lineContext.LineTo(PointAt(i));
                areaContext.LineTo(PointAt(i));
            }

            areaContext.LineTo(new Point(width, height));
            lineContext.EndFigure(isClosed: false);
            areaContext.EndFigure(isClosed: true);
        }

        using (context.PushOpacity(0.25))
        {
            context.DrawGeometry(stroke, null, area);
        }

        context.DrawGeometry(null, new Pen(stroke, 2, lineJoin: PenLineJoin.Round), line);

        Point PointAt(int index) => new(left + (index * step), 1 + ((height - 2) * (1 - (Math.Clamp(values[index], 0, 100) / 100))));
    }
}
