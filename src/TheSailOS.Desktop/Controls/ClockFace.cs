using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace TheSailOS.Desktop.Controls;

/// <summary>A clock with hands.</summary>
public sealed class ClockFace : Control
{
    public static readonly StyledProperty<TimeSpan> TimeProperty = AvaloniaProperty.Register<ClockFace, TimeSpan>(nameof(Time));

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<ClockFace, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> MarksProperty = AvaloniaProperty.Register<ClockFace, IBrush?>(nameof(Marks));

    /// <summary>The colour of the hand for the seconds.</summary>
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<ClockFace, IBrush?>(nameof(Accent));

    static ClockFace() => AffectsRender<ClockFace>(TimeProperty, StrokeProperty, MarksProperty, AccentProperty);

    /// <summary>Since midnight.</summary>
    public TimeSpan Time
    {
        get => GetValue(TimeProperty);
        set => SetValue(TimeProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public IBrush? Marks
    {
        get => GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Stroke is not { } stroke || Marks is not { } marks || Accent is not { } accent)
        {
            return;
        }

        double radius = (Math.Min(Bounds.Width, Bounds.Height) / 2) - 2;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(null, new Pen(marks, 2), center, radius, radius);
        for (int minute = 0; minute < 60; minute++)
        {
            bool isHour = minute % 5 == 0;
            context.DrawLine(new Pen(isHour ? stroke : marks, isHour ? 3 : 1), At(minute / 60.0, radius * (isHour ? 0.86 : 0.92)), At(minute / 60.0, radius * 0.96));
        }

        var round = new Pen(stroke, 7, lineCap: PenLineCap.Round);
        context.DrawLine(round, center, At(Time.TotalHours / 12, radius * 0.52));
        context.DrawLine(new Pen(stroke, 4, lineCap: PenLineCap.Round), center, At(Time.TotalMinutes / 60, radius * 0.78));
        context.DrawLine(new Pen(accent, 2, lineCap: PenLineCap.Round), At((Time.Seconds / 60.0) + 0.5, radius * 0.16), At(Time.Seconds / 60.0, radius * 0.84));
        context.DrawEllipse(accent, null, center, 5, 5);

        // From the top, clockwise.
        Point At(double turns, double distance) =>
            center + new Point(Math.Sin(2 * Math.PI * turns) * distance, -Math.Cos(2 * Math.PI * turns) * distance);
    }
}
