using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Packages.Ui;
using TheSailOS.Desktop.Apps.Browser;

namespace TheSailOS.Desktop.Apps.Packages;

/// <summary>Shows what a package has drawn, and tells it about the mouse and the keys.</summary>
internal sealed class AppCanvas : Control
{
    private readonly PackageAppViewModel _app;
    private readonly int _id;
    private readonly Dictionary<string, IBrush> _brushes = [];
    private AppElement _element;

    public AppCanvas(PackageAppViewModel app, AppElement element)
    {
        _app = app;
        _id = element.Id;
        _element = element;
        Focusable = true;
        FocusAdorner = null;
        ClipToBounds = true;
        ActualThemeVariantChanged += (_, _) =>
        {
            _brushes.Clear();
            _app.Post("size", _id, Bounds.Width, Bounds.Height);
        };
    }

    public void Follow(AppElement element)
    {
        if (!ReferenceEquals(_element.Shapes, element.Shapes))
        {
            InvalidateVisual();
        }

        _element = element;
    }

    public override void Render(DrawingContext context)
    {
        // Without this the mouse would go through the empty places.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        foreach (AppShape shape in _element.Shapes)
        {
            IBrush brush = GetBrush(shape.Color);
            switch (shape.Kind)
            {
                case AppShapeKind.Fill:
                    context.FillRectangle(brush, new Rect(Bounds.Size));
                    break;
                case AppShapeKind.Rectangle when shape is { Width: > 0, Height: > 0 }:
                    context.FillRectangle(brush, new Rect(shape.X, shape.Y, shape.Width, shape.Height));
                    break;
                case AppShapeKind.Circle when shape.Width > 0:
                    context.DrawEllipse(brush, null, new Point(shape.X, shape.Y), shape.Width, shape.Width);
                    break;
                case AppShapeKind.Line:
                    context.DrawLine(new Pen(brush, shape.Thickness), new Point(shape.X, shape.Y), new Point(shape.Width, shape.Height));
                    break;
                case AppShapeKind.Text when shape.Text.Length > 0:
                    // Letter by letter with a table, as web pages: a game draws its texts many times in a second.
                    var style = new TextStyle(shape.Width, 0);
                    foreach (GlyphRun run in PageFonts.Instance.Create(shape.Text, style, new Point(shape.X, shape.Y + PageFonts.Instance.GetAscent(style))))
                    {
                        context.DrawGlyphRun(brush, run);
                    }

                    break;
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(_element.Width > 0 ? _element.Width : 0, _element.Height > 0 ? _element.Height : 0);

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnSizeChanged(e);
        _app.Post("size", _id, e.NewSize.Width, e.NewSize.Height);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        Focus();
        Tell("press", e);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Tell("release", e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Tell("move", e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        TellKey(e, isDown: true);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        TellKey(e, isDown: false);
    }

    private void Tell(string kind, PointerEventArgs e)
    {
        if (_element.Events.Contains(kind))
        {
            Point place = e.GetPosition(this);
            _app.Post(kind, _id, place.X, place.Y);
        }
    }

    private void TellKey(KeyEventArgs e, bool isDown)
    {
        // Those with Alt and Ctrl belong to the desktop.
        if (_element.Events.Contains("key") && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            _app.Post("key", _id, e.Key == Key.Enter ? "Enter" : e.Key.ToString(), isDown);
            e.Handled = true;
        }
    }

    private IBrush GetBrush(string color)
    {
        if (!_brushes.TryGetValue(color, out IBrush? brush))
        {
            // A package may make a new colour for each picture.
            if (_brushes.Count > 200)
            {
                _brushes.Clear();
            }

            _brushes[color] = brush = AppColors.Find(this, color);
        }

        return brush;
    }
}
