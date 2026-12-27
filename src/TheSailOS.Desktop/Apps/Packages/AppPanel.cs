using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>Puts its children below or next to each other. What is left goes to those that want to grow.</summary>
internal sealed class AppPanel : Panel
{
    public static readonly AttachedProperty<bool> IsGrowingProperty = AvaloniaProperty.RegisterAttached<AppPanel, Control, bool>("IsGrowing");

    static AppPanel() => AffectsParentMeasure<AppPanel>(IsGrowingProperty);

    public Orientation Orientation { get; set; }

    public double Gap { get; set; }

    protected override Size MeasureOverride(Size availableSize)
    {
        bool isRow = Orientation == Orientation.Horizontal;
        double room = isRow ? availableSize.Width : availableSize.Height;
        double used = 0;
        double across = 0;
        Control[] shown = [.. Children.Where(static child => child.IsVisible)];
        double gaps = Math.Max(0, shown.Length - 1) * Gap;

        // Those that grow come last: they get what the others leave.
        foreach (Control child in shown.OrderBy(static child => child.GetValue(IsGrowingProperty)))
        {
            double left = Math.Max(0, room - used - gaps);
            child.Measure(isRow ? new Size(left, availableSize.Height) : new Size(availableSize.Width, left));
            used += isRow ? child.DesiredSize.Width : child.DesiredSize.Height;
            across = Math.Max(across, isRow ? child.DesiredSize.Height : child.DesiredSize.Width);
        }

        return isRow ? new Size(used + gaps, across) : new Size(across, used + gaps);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        bool isRow = Orientation == Orientation.Horizontal;
        Control[] shown = [.. Children.Where(static child => child.IsVisible)];
        int growing = shown.Count(static child => child.GetValue(IsGrowingProperty));
        double wanted = shown.Sum(child => isRow ? child.DesiredSize.Width : child.DesiredSize.Height) + (Math.Max(0, shown.Length - 1) * Gap);
        double more = growing == 0 ? 0 : Math.Max(0, (isRow ? finalSize.Width : finalSize.Height) - wanted) / growing;
        double place = 0;
        foreach (Control child in shown)
        {
            double length = (isRow ? child.DesiredSize.Width : child.DesiredSize.Height) + (child.GetValue(IsGrowingProperty) ? more : 0);
            child.Arrange(isRow ? new Rect(place, 0, length, finalSize.Height) : new Rect(0, place, finalSize.Width, length));
            place += length + Gap;
        }

        return finalSize;
    }
}
