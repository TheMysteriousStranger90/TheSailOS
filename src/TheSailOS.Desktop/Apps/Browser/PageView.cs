using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    /// <summary>Each one is a control with everything that belongs to it.</summary>
    private const int MaximumFields = 150;

    private static readonly ImmutableSolidColorBrush s_found = new(Color.Parse("#FFE066"));
    private static readonly ImmutableSolidColorBrush s_current = new(Color.Parse("#FF9632"));
    private static readonly ImmutableSolidColorBrush s_foundText = new(Colors.Black);
    private static readonly ImmutableSolidColorBrush s_accent = new(Color.Parse("#68217A"));
    private static readonly ImmutableSolidColorBrush s_paper = new(Colors.White);
    private static readonly ImmutableSolidColorBrush s_dead = new(Color.Parse("#8F8F9D"));
    private static readonly ImmutablePen s_edge = new(s_dead);
    private static readonly ImmutablePen s_mark = new(s_paper, 2);

    private readonly Dictionary<uint, ImmutableSolidColorBrush> _brushes = [];

    /// <summary>What was drawn shortly before. While scrolling nearly everything is there again.</summary>
    private readonly Dictionary<PageFragment, IReadOnlyList<GlyphRun>> _texts = [];
    private Rect _viewport;
    private readonly Dictionary<HtmlNode, PageField> _fields = [];
    private PageField? _focused;
    private HtmlNode? _pressedNode;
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
            Tab?.NotePlace(_viewport.Y, Scroller?.Viewport.Height ?? _viewport.Height);
        };
        AddHandler(KeyDownEvent, OnFieldKey, RoutingStrategies.Tunnel);
        AddHandler(GotFocusEvent, (_, _) => NoteFocus());
        AddHandler(LostFocusEvent, (_, _) => Dispatcher.UIThread.Post(NoteFocus, DispatcherPriority.Input));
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
            else if (fragment.Control is { } control)
            {
                DrawControl(context, control, fragment, place);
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

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (PageField field in _fields.Values)
        {
            field.View.Measure(field.Place.Size);
        }

        return Page is { } page ? new Size(page.Width, page.Height) : default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (PageField field in _fields.Values)
        {
            field.View.Arrange(field.Place);
        }

        return finalSize;
    }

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
                old.FieldRequested -= TakeField;
            }

            if (current is not null)
            {
                current.PageChanged += ShowChange;
                current.ScrollRequested += ScrollTo;
                current.FieldRequested += TakeField;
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
        Point point = e.GetPosition(this);
        int link = FindLink(point);
        bool isButton = Page?.FindControl(point.X, point.Y) is { IsDisabled: false, Kind: PageControlKind.Button };
        Cursor = link >= 0 || isButton ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
        Tab?.ShowTarget(link);
        Tab?.Runtime?.Hover(Page?.FindNode(point.X, point.Y), point.X, point.Y - _viewport.Y);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Tab?.ShowTarget(-1);
        Tab?.Runtime?.Hover(null, 0, 0);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (IsInField(e.Source))
        {
            return;
        }

        Focus();
        Point point = e.GetPosition(this);
        _pressedLink = FindLink(point);
        _pressedNode = Page?.FindNode(point.X, point.Y);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        if (IsInField(e.Source))
        {
            return;
        }

        Point point = e.GetPosition(this);
        int link = FindLink(point);
        bool isNewTab = e.InitialPressMouseButton == MouseButton.Middle || e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (Tab is { Runtime: { } runtime, IsReading: false } && e.InitialPressMouseButton != MouseButton.Right
            && Page?.FindNode(point.X, point.Y) is { } node && node == _pressedNode && (runtime.Page.HasScripts || link < 0))
        {
            runtime.Click(node, point.X, point.Y - _viewport.Y, isNewTab);
        }
        else if (link >= 0 && link == _pressedLink)
        {
            Tab?.OpenLink(link, isNewTab);
        }

        (_pressedLink, _pressedNode) = (-1, null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (IsInField(e.Source))
        {
            return;
        }

        TellKey(null, e, isDown: true);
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

    protected override void OnKeyUp(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyUp(e);
        TellKey(_focused, e, isDown: false);
    }

    private bool IsInField(object? source) => source is Visual visual && visual != this && _fields.Values.Any(field => field.View == visual || field.View.IsVisualAncestorOf(visual));

    /// <summary>Before the field itself takes the key.</summary>
    private void OnFieldKey(object? sender, KeyEventArgs e)
    {
        if (_focused is { } field && IsInField(e.Source))
        {
            field.TellText();
            TellKey(field, e, isDown: true);
            if (e.Key == Key.Enter)
            {
                field.HasChanged = false;
                e.Handled = field.View is TextBox { AcceptsReturn: false };
            }
        }
    }

    private void TellKey(PageField? field, KeyEventArgs e, bool isDown)
    {
        if (Tab?.Runtime is { } runtime && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            runtime.Press(field?.Node, NameOf(e), CodeOf(e.Key), isDown, field?.HasChanged == true);
        }
    }

    /// <summary>What the web calls a key.</summary>
    private static string NameOf(KeyEventArgs e) => e.Key switch
    {
        Key.Left => "ArrowLeft",
        Key.Right => "ArrowRight",
        Key.Up => "ArrowUp",
        Key.Down => "ArrowDown",
        Key.Space => " ",
        Key.Enter => "Enter",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        Key.Back => "Backspace",
        Key.LeftShift or Key.RightShift => "Shift",
        Key.LeftCtrl or Key.RightCtrl => "Control",
        Key.LeftAlt or Key.RightAlt => "Alt",
        _ => e.KeySymbol is { Length: 1 } symbol && !char.IsControl(symbol[0]) ? symbol : e.Key.ToString(),
    };

    private static string CodeOf(Key key) => key switch
    {
        >= Key.A and <= Key.Z => "Key" + key,
        >= Key.D0 and <= Key.D9 => "Digit" + (char)('0' + (key - Key.D0)),
        Key.Left => "ArrowLeft",
        Key.Right => "ArrowRight",
        Key.Up => "ArrowUp",
        Key.Down => "ArrowDown",
        Key.Back => "Backspace",
        Key.Enter => "Enter",
        Key.PageUp => "PageUp",
        Key.PageDown => "PageDown",
        _ => key.ToString(),
    };

    /// <summary>The page hears which of its fields has the keys.</summary>
    private void NoteFocus()
    {
        var element = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() as Visual;
        PageField? field = element is null ? null : _fields.Values.FirstOrDefault(each => each.View == element || each.View.IsVisualAncestorOf(element));
        if (field == _focused)
        {
            return;
        }

        bool hasChanged = _focused?.HasChanged == true;
        _focused = field;
        if (field is not null)
        {
            field.HasChanged = false;
        }

        Tab?.Runtime?.Focus(field?.Node, hasChanged && Tab.Runtime.Page.HasScripts);
    }

    private void TakeField(HtmlNode? node, bool isWrong)
    {
        if (node is null)
        {
            if (_focused is not null)
            {
                Focus();
            }

            return;
        }

        if (!_fields.TryGetValue(node, out PageField? field))
        {
            return;
        }

        field.View.Focus();
        if (field.Place.Y < _viewport.Y || field.Place.Bottom > _viewport.Bottom)
        {
            ScrollTo(field.Place.Y - LineStep);
        }

        if (isWrong)
        {
            field.Warn(Tab!.L.Current.Apps.FillField);
        }
    }

    /// <summary>Puts the fields where the new layout wants them. One that somebody types into stays the same control.</summary>
    private void PlaceFields()
    {
        var left = new HashSet<HtmlNode>(_fields.Keys);
        PageField? first = null;
        foreach (PageFragment fragment in Page?.Controls.Where(static fragment => fragment.Control!.Kind is PageControlKind.Line or PageControlKind.Password or PageControlKind.Text or PageControlKind.List).Take(MaximumFields) ?? [])
        {
            PageControl control = fragment.Control!;
            if (_fields.TryGetValue(control.Node, out PageField? field))
            {
                field.Follow(control);
                left.Remove(control.Node);
            }
            else
            {
                _fields[control.Node] = field = new PageField(control, OnFieldChanged);
                LogicalChildren.Add(field.View);
                VisualChildren.Add(field.View);
                first ??= control is { TakesKeys: true, IsDisabled: false } ? field : null;
            }

            field.Place = new Rect(fragment.X, fragment.Y, fragment.Width, fragment.Height);
        }

        foreach (HtmlNode node in left)
        {
            PageField field = _fields[node];
            _fields.Remove(node);
            VisualChildren.Remove(field.View);
            LogicalChildren.Remove(field.View);
        }

        if (first is not null)
        {
            Dispatcher.UIThread.Post(() => first.View.Focus(), DispatcherPriority.Input);
        }
    }

    private void OnFieldChanged(PageField field)
    {
        if (field.View is ComboBox)
        {
            Tab?.Runtime?.Choose(field.Node, field.Index);
        }
        else
        {
            Tab?.Runtime?.Type(field.Node, field.Text);
        }
    }

    private void DrawControl(DrawingContext context, PageControl control, PageFragment fragment, Rect place)
    {
        Rect box = place.Deflate(0.5);
        ImmutableSolidColorBrush fill = control.IsDisabled ? s_dead : s_accent;
        switch (control.Kind)
        {
            case PageControlKind.Box:
                box = box.Deflate(1);
                context.DrawRectangle(control.IsChosen ? fill : s_paper, s_edge, box, 3, 3);
                if (control.IsChosen)
                {
                    var middle = new Point(box.X + (box.Width * 0.42), box.Y + (box.Height * 0.72));
                    context.DrawLine(s_mark, new Point(box.X + (box.Width * 0.22), box.Y + (box.Height * 0.52)), middle);
                    context.DrawLine(s_mark, middle, new Point(box.X + (box.Width * 0.78), box.Y + (box.Height * 0.28)));
                }

                break;
            case PageControlKind.Choice:
                box = box.Deflate(1);
                context.DrawEllipse(s_paper, s_edge, box.Center, box.Width / 2, box.Height / 2);
                if (control.IsChosen)
                {
                    context.DrawEllipse(fill, null, box.Center, box.Width / 4, box.Height / 4);
                }

                break;
            case PageControlKind.Button:
                context.DrawRectangle(GetBrush(fragment.Color), fragment.BorderColor >> 24 > 0 ? new ImmutablePen(GetBrush(fragment.BorderColor)) : null, box, 4, 4);
                if (fragment is { Text: { Length: > 0 } label, Style: { } style })
                {
                    PageFonts fonts = PageFonts.Instance;
                    TextStyle shown = control.IsDisabled ? style with { Color = 0xFF8F8F9D } : style;
                    double left = place.X + Math.Max(2, (place.Width - fonts.Measure(label, style)) / 2);
                    double baseline = place.Y + ((place.Height - fonts.GetAscent(style) - fonts.GetDescent(style)) / 2) + fonts.GetAscent(style);
                    using (context.PushClip(place))
                    {
                        if (!_texts.TryGetValue(fragment, out IReadOnlyList<GlyphRun>? runs))
                        {
                            _texts[fragment] = runs = fonts.Create(label, style, new Point(left, baseline));
                        }

                        foreach (GlyphRun run in runs)
                        {
                            context.DrawGlyphRun(GetBrush(shown.Color), run);
                        }
                    }
                }

                break;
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
        PlaceFields();
        InvalidateMeasure();
        InvalidateArrange();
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
