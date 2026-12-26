using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace TheSailOS.Desktop.Apps.Games;

/// <summary>
/// Draws a game of type <typeparamref name="TGame"/> in square fields as large as possible, passes keys and mouse on, and
/// lets the time of the game go by while somebody looks at it.
/// </summary>
public abstract class GameBoard<TGame> : Control
    where TGame : GameViewModel
{
    private static readonly TimeSpan s_interval = TimeSpan.FromMilliseconds(30);

    private readonly DispatcherTimer _timer = new() { Interval = s_interval };
    private long _lastTick;

    protected GameBoard()
    {
        Focusable = true;
        FocusAdorner = null;
        Classes.Add("start");
        _timer.Tick += (_, _) => Tick();
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    protected TGame? Game { get; private set; }

    /// <summary>The size of the board in fields.</summary>
    protected abstract Size Fields { get; }

    /// <summary>The side of a field, in whole pixels.</summary>
    protected double FieldSize => Math.Max(4, Math.Floor(Math.Min(Bounds.Width / Fields.Width, Bounds.Height / Fields.Height)));

    /// <summary>The board in the middle of the control.</summary>
    protected Rect BoardBounds
    {
        get
        {
            Size size = Fields * FieldSize;
            return new Rect(new Point(Math.Floor((Bounds.Width - size.Width) / 2), Math.Floor((Bounds.Height - size.Height) / 2)), size);
        }
    }

    public sealed override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Game is not null)
        {
            Draw(context, BoardBounds, FieldSize);
        }
    }

    /// <summary>The place of a field, for tests.</summary>
    internal Rect GetBounds(int column, int row) => new(BoardBounds.TopLeft + new Point(column * FieldSize, row * FieldSize), new Size(FieldSize, FieldSize));

    protected abstract void Draw(DrawingContext context, Rect board, double field);

    /// <returns>Whether the key means something here.</returns>
    protected abstract bool Press(Key key, KeyModifiers modifiers);

    /// <summary>A click on a field.</summary>
    protected virtual void Click(int column, int row, bool isRight)
    {
    }

    protected IBrush GetBrush(string name) => this.TryFindResource(name, ActualThemeVariant, out object? found) && found is IBrush brush ? brush : Brushes.Gray;

    /// <summary>Writes a text into the middle of a rectangle.</summary>
    protected void DrawText(DrawingContext context, string text, Rect place, double size, IBrush brush)
    {
        ArgumentNullException.ThrowIfNull(context);
        var formatted = new FormattedText(
            text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(TextElement.GetFontFamily(this), weight: FontWeight.SemiBold), size, brush);
        context.DrawText(formatted, new Point(place.Center.X - (formatted.Width / 2), place.Center.Y - (formatted.Height / 2)));
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Game is not null)
        {
            Game.Changed -= InvalidateVisual;
            Game.PropertyChanged -= OnGameChanged;
        }

        Game = DataContext as TGame;
        if (Game is not null)
        {
            Game.Changed += InvalidateVisual;
            Game.PropertyChanged += OnGameChanged;
        }

        FollowClock();
        InvalidateVisual();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        FollowClock();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);

        // Another window, the menu or a question: nobody can play now.
        Game?.Pause();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (Game is not { } game || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        if (game.IsOver && e.Key == Key.Enter)
        {
            game.StartNew();
            e.Handled = true;
        }
        else if (e.Key == Key.P && game.HasClock)
        {
            game.TogglePause();
            e.Handled = true;
        }
        else
        {
            e.Handled = Press(e.Key, e.KeyModifiers);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        Focus();
        e.Handled = true;
        if (Game is not { } game)
        {
            return;
        }

        if (game.IsPaused)
        {
            game.TogglePause();
            return;
        }

        Point place = e.GetPosition(this) - BoardBounds.TopLeft;
        if (place.X >= 0 && place.Y >= 0 && place.X < BoardBounds.Width && place.Y < BoardBounds.Height)
        {
            Click((int)(place.X / FieldSize), (int)(place.Y / FieldSize), e.GetCurrentPoint(this).Properties.IsRightButtonPressed);
        }
    }

    private void OnGameChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName is null or "" or nameof(GameViewModel.IsRunning))
        {
            FollowClock();
        }
    }

    private void FollowClock()
    {
        bool isRunning = Game is { IsRunning: true } && TopLevel.GetTopLevel(this) is not null;
        if (isRunning != _timer.IsEnabled)
        {
            _lastTick = Stopwatch.GetTimestamp();
            _timer.IsEnabled = isRunning;
        }
    }

    private void Tick()
    {
        TimeSpan time = Stopwatch.GetElapsedTime(_lastTick);
        _lastTick = Stopwatch.GetTimestamp();
        if (IsEffectivelyVisible)
        {
            Game?.Tick(time);
        }
        else
        {
            // Minimized, or on another desktop.
            Game?.Pause();
        }
    }
}
