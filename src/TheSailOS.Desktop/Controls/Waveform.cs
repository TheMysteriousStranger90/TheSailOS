using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;

namespace TheSailOS.Desktop.Controls;

/// <summary>How loud a sound is over its time. What was played has a colour; a click goes to another place.</summary>
public sealed class Waveform : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>> LevelsProperty =
        AvaloniaProperty.Register<Waveform, IReadOnlyList<double>>(nameof(Levels), []);

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<Waveform, double>(nameof(Progress), defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<IBrush?> PlayedProperty = AvaloniaProperty.Register<Waveform, IBrush?>(nameof(Played));

    public static readonly StyledProperty<IBrush?> RestProperty = AvaloniaProperty.Register<Waveform, IBrush?>(nameof(Rest));

    static Waveform() => AffectsRender<Waveform>(LevelsProperty, ProgressProperty, PlayedProperty, RestProperty);

    /// <summary>From 0 to 1, a bar for each.</summary>
    public IReadOnlyList<double> Levels
    {
        get => GetValue(LevelsProperty);
        set => SetValue(LevelsProperty, value);
    }

    /// <summary>From 0 to 1.</summary>
    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public IBrush? Played
    {
        get => GetValue(PlayedProperty);
        set => SetValue(PlayedProperty, value);
    }

    public IBrush? Rest
    {
        get => GetValue(RestProperty);
        set => SetValue(RestProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Levels.Count == 0 || Played is not { } played || Rest is not { } rest)
        {
            return;
        }

        double step = Bounds.Width / Levels.Count;
        double width = Math.Max(1, Math.Floor(step * 0.65));
        for (int i = 0; i < Levels.Count; i++)
        {
            double height = Math.Max(2, Math.Round(Levels[i] * (Bounds.Height - 2)));
            context.FillRectangle((i + 0.5) / Levels.Count <= Progress ? played : rest, new Rect(Math.Round(i * step), Math.Round((Bounds.Height - height) / 2), width, height));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (Levels.Count > 0 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            SetCurrentValue(ProgressProperty, Math.Clamp(e.GetPosition(this).X / Bounds.Width, 0, 1));
            e.Handled = true;
        }
    }
}
