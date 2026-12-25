using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace TheSailOS.Desktop.Controls;

/// <summary>An icon drawn with a line in the colour of the text around it.</summary>
public sealed class IconView : Control
{
    public static readonly StyledProperty<string?> IconProperty = AvaloniaProperty.Register<IconView, string?>(nameof(Icon));

    /// <summary>The square in which the icons are designed.</summary>
    private const double DesignSize = 24;
    private const double LineWidth = 1.8;

    static IconView() => AffectsRender<IconView>(IconProperty, TextElement.ForegroundProperty);

    /// <summary>The name of an outline in <c>Theme/Icons.axaml</c>, without the prefix.</summary>
    public string? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        if (Icon is not { } icon
            || !this.TryFindResource($"Icon.{icon}", out object? resource) || resource is not Geometry data
            || TextElement.GetForeground(this) is not { } brush)
        {
            return;
        }

        double scale = Math.Min(Bounds.Width, Bounds.Height) / DesignSize;
        using (context.PushTransform(Matrix.CreateScale(scale, scale)))
        {
            context.DrawGeometry(null, new Pen(brush, LineWidth, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), data);
        }
    }
}
