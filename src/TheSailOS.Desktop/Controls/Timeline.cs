using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace TheSailOS.Desktop.Controls;

/// <summary>
/// Moments from left to right, a bar for each change and a flag for each snapshot. A needle stands at the chosen one;
/// what came after it is dimmed. The mouse, the wheel and the arrow keys move the needle.
/// </summary>
public sealed class Timeline : Control
{
    public static readonly StyledProperty<IReadOnlyList<TimelineMark>> MarksProperty =
        AvaloniaProperty.Register<Timeline, IReadOnlyList<TimelineMark>>(nameof(Marks), []);

    public static readonly StyledProperty<int> SelectedIndexProperty =
        AvaloniaProperty.Register<Timeline, int>(nameof(SelectedIndex), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IBrush?> StrokeProperty = AvaloniaProperty.Register<Timeline, IBrush?>(nameof(Stroke));

    public static readonly StyledProperty<IBrush?> NeedleProperty = AvaloniaProperty.Register<Timeline, IBrush?>(nameof(Needle));

    public static readonly StyledProperty<IBrush?> LabelProperty = AvaloniaProperty.Register<Timeline, IBrush?>(nameof(Label));

    private const double Step = 18;
    private const double Border = 20;
    private const double LabelHeight = 22;
    private const double LabelSize = 12;
    private const double Dimmed = 0.35;

    /// <summary>The first moment that is shown if there are more than fit.</summary>
    private int _first;

    static Timeline()
    {
        AffectsRender<Timeline>(MarksProperty, SelectedIndexProperty, StrokeProperty, NeedleProperty, LabelProperty);
        FocusableProperty.OverrideDefaultValue<Timeline>(true);

        // It draws its own frame.
        FocusAdornerProperty.OverrideDefaultValue<Timeline>(null);
    }

    public IReadOnlyList<TimelineMark> Marks
    {
        get => GetValue(MarksProperty);
        set => SetValue(MarksProperty, value);
    }

    public int SelectedIndex
    {
        get => GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public IBrush? Stroke
    {
        get => GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    /// <summary>The colour of the chosen moment.</summary>
    public IBrush? Needle
    {
        get => GetValue(NeedleProperty);
        set => SetValue(NeedleProperty, value);
    }

    /// <summary>The colour of the days and of the line below the bars.</summary>
    public IBrush? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private int VisibleCount => Math.Max(1, (int)((Bounds.Width - (2 * Border)) / Step) + 1);

    /// <summary>Where a moment is, for tests.</summary>
    internal Point PointOf(int index) => new(Border + ((index - _first) * Step), (Bounds.Height - LabelHeight) / 2);

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Without this the mouse would hit only the bars.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Marks.Count == 0 || Stroke is not { } stroke || Needle is not { } needle || Label is not { } label)
        {
            return;
        }

        ShowSelected();
        double ground = Math.Round(Bounds.Height - LabelHeight);
        int end = Math.Min(Marks.Count, _first + VisibleCount);
        context.FillRectangle(label, new Rect(Border - 8, ground, Math.Max(0, ((end - _first - 1) * Step) + 16), 1));
        DrawDays(context, label, ground, end);
        for (int i = _first; i < end; i++)
        {
            TimelineMark mark = Marks[i];
            using (context.PushOpacity(i > SelectedIndex || mark.IsFaded ? Dimmed : 1))
            {
                if (mark.IsSnapshot)
                {
                    DrawFlag(context, stroke, PointOf(i).X, ground);
                }
                else
                {
                    double height = Math.Min(ground - 12, 8 + (9 * Math.Log2(mark.Weight + 1)));
                    context.DrawRectangle(stroke, null, new RoundedRect(new Rect(PointOf(i).X - 3, ground - height, 6, height), 3, 3, 0, 0));
                }
            }
        }

        double x = PointOf(Math.Clamp(SelectedIndex, _first, end - 1)).X;
        context.FillRectangle(needle, new Rect(x - 1, 4, 2, ground - 4));
        context.DrawEllipse(needle, null, new Point(x, ground), 5, 5);
        context.DrawEllipse(needle, null, new Point(x, 6), 4, 4);
        if (IsFocused)
        {
            context.DrawRectangle(null, new Pen(needle, 1), new Rect(Bounds.Size).Deflate(1.5), 6, 6);
        }
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Pointer.Capture(this);
            Focus();
            SelectAt(e.GetPosition(this).X);
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
        {
            SelectAt(e.GetPosition(this).X);
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerWheelChanged(e);
        Select(SelectedIndex + Math.Sign(e.Delta.Y + e.Delta.X));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        int? wanted = e.KeyModifiers != KeyModifiers.None ? null : e.Key switch
        {
            Key.Left => SelectedIndex - 1,
            Key.Right => SelectedIndex + 1,
            Key.PageUp => SelectedIndex - 10,
            Key.PageDown => SelectedIndex + 10,
            Key.Home => 0,
            Key.End => Marks.Count - 1,
            _ => null,
        };
        if (wanted is { } index)
        {
            Select(index);
            e.Handled = true;
        }
    }

    private void SelectAt(double x) => Select(_first + (int)Math.Round((x - Border) / Step));

    private void Select(int index)
    {
        if (Marks.Count > 0)
        {
            SetCurrentValue(SelectedIndexProperty, Math.Clamp(index, 0, Marks.Count - 1));
        }
    }

    private void ShowSelected()
    {
        int count = VisibleCount;
        int selected = Math.Clamp(SelectedIndex, 0, Marks.Count - 1);
        if (selected < _first)
        {
            _first = selected;
        }
        else if (selected >= _first + count)
        {
            _first = selected - count + 1;
        }

        _first = Math.Clamp(_first, 0, Math.Max(0, Marks.Count - count));
    }

    private void DrawDays(DrawingContext context, IBrush label, double ground, int end)
    {
        double free = 0;
        for (int i = _first; i < end; i++)
        {
            if (i > _first && Marks[i].Day == Marks[i - 1].Day)
            {
                continue;
            }

            double x = PointOf(i).X - 3;
            var text = new FormattedText(
                Marks[i].Day, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this)), LabelSize, label);
            if (x >= free && x + text.Width <= Bounds.Width)
            {
                context.DrawText(text, new Point(x, ground + 5));
                free = x + text.Width + 12;
            }
        }
    }

    private static void DrawFlag(DrawingContext context, IBrush brush, double x, double ground)
    {
        const double Height = 34;
        context.FillRectangle(brush, new Rect(x - 1, ground - Height, 2, Height));
        var flag = new StreamGeometry();
        using (StreamGeometryContext geometry = flag.Open())
        {
            geometry.BeginFigure(new Point(x + 1, ground - Height), isFilled: true);
            geometry.LineTo(new Point(x + 13, ground - Height + 5));
            geometry.LineTo(new Point(x + 1, ground - Height + 11));
            geometry.EndFigure(isClosed: true);
        }

        context.DrawGeometry(brush, null, flag);
    }
}
