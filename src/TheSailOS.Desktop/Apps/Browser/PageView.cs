using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using TheSailOS.Core.Applications.Web;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>
/// Draws a web page. It is as high as the whole page and stands in a <see cref="ScrollViewer"/>, but draws only what can
/// be seen.
/// </summary>
public sealed class PageView : Control
{
    public static readonly StyledProperty<BrowserTabViewModel?> TabProperty = AvaloniaProperty.Register<PageView, BrowserTabViewModel?>(nameof(Tab));

    private const double LineStep = 60;
    private const int MaximumKeptTexts = 600;

    private static readonly ImmutableSolidColorBrush s_found = new(Color.Parse("#FFE066"));
    private static readonly ImmutableSolidColorBrush s_current = new(Color.Parse("#FF9632"));
    private static readonly ImmutableSolidColorBrush s_foundText = new(Colors.Black);

    private readonly Dictionary<uint, ImmutableSolidColorBrush> _brushes = [];

    /// <summary>What was drawn shortly before. While scrolling nearly everything is there again.</summary>
    private readonly Dictionary<PageFragment, IReadOnlyList<GlyphRun>> _texts = [];
    private Rect _viewport;
    private int _pressedLink = -1;
    private bool _wantsKeys;

    static PageView()
    {
        FocusableProperty.OverrideDefaultValue<PageView>(true);
        FocusAdornerProperty.OverrideDefaultValue<PageView>(null);
    }

    public PageView()
    {
        ClipToBounds = true;
        EffectiveViewportChanged += (_, args) =>
        {
            _viewport = args.EffectiveViewport;
            InvalidateVisual();
            Tab?.NotePlace(_viewport.Y);
        };
    }

    public BrowserTabViewModel? Tab
    {
        get => GetValue(TabProperty);
        set => SetValue(TabProperty, value);
    }

    private PageLayout? Page => Tab?.Layout;

    private ScrollViewer? Scroller => this.FindAncestorOfType<ScrollViewer>();

    /// <summary>Takes the keys, now or as soon as a page is there.</summary>
    public void TakeKeys()
    {
        // Focus() may say yes for something that cannot be seen, and changes nothing then.
        Focus();
        _wantsKeys = !IsFocused;
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (Tab is not { Layout: { } page } tab)
        {
            return;
        }

        context.FillRectangle(GetBrush(tab.Paper), new Rect(Bounds.Size));
        if (_texts.Count > MaximumKeptTexts)
        {
            ForgetTexts();
        }

        double top = Math.Max(0, _viewport.Y);
        double bottom = Math.Min(Bounds.Height, _viewport.Bottom);
        ILookup<PageFragment, PageMatch> matches = tab.Matches.SelectMany(static hit => hit).Where(match => match.Fragment.Y < bottom && match.Fragment.Y + match.Fragment.Height > top)
            .ToLookup(static match => match.Fragment);
        foreach (PageFragment fragment in page.GetVisible(top, bottom))
        {
            var place = new Rect(fragment.X, fragment.Y, fragment.Width, fragment.Height);
            if (fragment.Picture is { } source)
            {
                if (tab.FindPicture(source) is { } picture)
                {
                    context.DrawImage(picture, place);
                }
            }
            else if (fragment is { Text: { } text, Style: { } style })
            {
                DrawText(context, fragment, text, style, matches[fragment]);
            }
            else if (fragment.Color >> 24 > 0 && place is { Width: > 0, Height: > 0 })
            {
                context.FillRectangle(GetBrush(fragment.Color), place);
            }
        }
    }

    protected override Size MeasureOverride(Size availableSize) => Page is { } page ? new Size(page.Width, page.Height) : default;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TabProperty)
        {
            (BrowserTabViewModel? old, BrowserTabViewModel? current) = change.GetOldAndNewValue<BrowserTabViewModel?>();
            if (old is not null)
            {
                old.PageChanged -= ShowChange;
                old.ScrollRequested -= ScrollTo;
            }

            if (current is not null)
            {
                current.PageChanged += ShowChange;
                current.ScrollRequested += ScrollTo;
            }

            ShowChange();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ForgetTexts();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        int link = FindLink(e.GetPosition(this));
        Cursor = link >= 0 ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        Tab?.ShowTarget(link);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Tab?.ShowTarget(-1);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        Focus();
        _pressedLink = FindLink(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        int link = FindLink(e.GetPosition(this));
        if (link >= 0 && link == _pressedLink)
        {
            Tab?.OpenLink(link, e.InitialPressMouseButton == MouseButton.Middle || e.KeyModifiers.HasFlag(KeyModifiers.Control));
        }

        _pressedLink = -1;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Handled || Scroller is not { } scroller || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift))
        {
            return;
        }

        double page = Math.Max(LineStep, scroller.Viewport.Height - LineStep);
        double? target = e.Key switch
        {
            Key.Down => scroller.Offset.Y + LineStep,
            Key.Up => scroller.Offset.Y - LineStep,
            Key.PageDown => scroller.Offset.Y + page,
            Key.PageUp => scroller.Offset.Y - page,
            Key.Space => scroller.Offset.Y + (e.KeyModifiers == KeyModifiers.Shift ? -page : page),
            Key.Home => 0,
            Key.End => Bounds.Height,
            _ => null,
        };
        if (target is { } place)
        {
            ScrollTo(place);
            e.Handled = true;
        }
    }

    private int FindLink(Point point) => Page?.FindLink(point.X, point.Y) ?? -1;

    private void ScrollTo(double place)
    {
        if (Scroller is { } scroller)
        {
            // The page may be new, and the viewer would not know yet how high it is.
            scroller.UpdateLayout();
            scroller.Offset = new Vector(scroller.Offset.X, Math.Clamp(place, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        }
    }

    private void ShowChange()
    {
        ForgetTexts();
        InvalidateMeasure();
        InvalidateVisual();
        if (Page is not null && (_wantsKeys || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null))
        {
            // A control that has just appeared can take them only after the next layout.
            Dispatcher.UIThread.Post(TakeKeys, DispatcherPriority.Input);
        }
    }

    private void ForgetTexts()
    {
        foreach (GlyphRun run in _texts.Values.SelectMany(static runs => runs))
        {
            run.Dispose();
        }

        _texts.Clear();
    }

    private void DrawText(DrawingContext context, PageFragment fragment, string text, TextStyle style, IEnumerable<PageMatch> matches)
    {
        double baseline = fragment.Y + fragment.Baseline;
        ImmutableSolidColorBrush brush = GetBrush(style.Color);
        bool isFound = false;
        foreach (PageMatch match in matches)
        {
            isFound = true;
            double start = PageFonts.Instance.Measure(text.AsSpan(0, match.Start), style);
            double length = PageFonts.Instance.Measure(text.AsSpan(match.Start, match.Length), style);
            context.FillRectangle(Tab!.IsCurrentMatch(match) ? s_current : s_found, new Rect(fragment.X + start, fragment.Y, length, fragment.Height));
        }

        if (!_texts.TryGetValue(fragment, out IReadOnlyList<GlyphRun>? runs))
        {
            _texts[fragment] = runs = PageFonts.Instance.Create(text, style, new Point(fragment.X, baseline));
        }

        // Light letters could not be read on the bright mark.
        brush = isFound && CssColor.Lightness(style.Color) > 110 ? s_foundText : brush;
        using (style.IsItalic ? context.PushTransform(PageFonts.GetSlant(baseline)) : default(DrawingContext.PushedState?))
        {
            foreach (GlyphRun run in runs)
            {
                context.DrawGlyphRun(brush, run);
            }
        }

        double thickness = Math.Max(1, Math.Round(style.Size / 16));
        if (style.IsUnderlined)
        {
            context.FillRectangle(brush, new Rect(fragment.X, Math.Round(baseline + (style.Size * 0.12)), fragment.Width, thickness));
        }

        if (style.IsStruck)
        {
            context.FillRectangle(brush, new Rect(fragment.X, Math.Round(baseline - (style.Size * 0.28)), fragment.Width, thickness));
        }
    }

    private ImmutableSolidColorBrush GetBrush(uint color)
    {
        if (!_brushes.TryGetValue(color, out ImmutableSolidColorBrush? brush))
        {
            _brushes[color] = brush = new ImmutableSolidColorBrush(Color.FromUInt32(color));
        }

        return brush;
    }
}
