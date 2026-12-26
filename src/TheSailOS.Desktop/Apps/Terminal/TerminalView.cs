using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;
using TheSailOS.Core.Consoles;
using TheSailOS.Desktop.Controls;

namespace TheSailOS.Desktop.Apps.Terminal;

/// <summary>Shows a <see cref="TerminalScreen"/> and gives it the keys. It is dark in every theme, as programs expect of a console.</summary>
public sealed class TerminalView : Control
{
    public static readonly StyledProperty<TerminalScreen?> ScreenProperty = AvaloniaProperty.Register<TerminalView, TerminalScreen?>(nameof(Screen));

    /// <summary>What the context menu calls copying.</summary>
    public static readonly StyledProperty<string> CopyTextProperty = AvaloniaProperty.Register<TerminalView, string>(nameof(CopyText), "Copy");

    /// <summary>What the context menu calls pasting.</summary>
    public static readonly StyledProperty<string> PasteTextProperty = AvaloniaProperty.Register<TerminalView, string>(nameof(PasteText), "Paste");

    private const double Margins = 8;
    private const int WheelLines = 3;

    private static readonly ImmutableSolidColorBrush s_background = new(Color.Parse("#141417"));
    private static readonly ImmutableSolidColorBrush s_selection = new(Color.Parse("#4B3A66"));
    private static readonly ImmutableSolidColorBrush s_cursor = new(Color.Parse("#C084FC"));

    /// <summary>In the order of <see cref="ConsoleColor"/>, bright enough for the dark background.</summary>
    private static readonly ImmutableSolidColorBrush[] s_colors =
    [
        .. new[]
        {
            "#6B7280", "#60A5FA", "#4ADE80", "#2DD4BF", "#F87171", "#C084FC", "#FBBF24", "#CBD0D8",
            "#8B93A1", "#93C5FD", "#86EFAC", "#67E8F9", "#FCA5A5", "#D8B4FE", "#FDE68A", "#F7FAFC",
        }.Select(color => new ImmutableSolidColorBrush(Color.Parse(color))),
    ];

    private readonly StringBuilder _run = new();
    private TerminalCell[] _cells = [];

    /// <summary>1 while a redraw is on its way, so that a program that writes much does not ask for more.</summary>
    private int _isRequested;

    /// <summary>How many lines the user has scrolled up.</summary>
    private int _scrolled;
    private (int Line, int Column)? _selectionStart;
    private (int Line, int Column) _selectionEnd;

    static TerminalView()
    {
        AffectsRender<TerminalView>(IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<TerminalView>(true);
    }

    public TerminalView()
    {
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Ibeam);

        var copy = new MenuItem { [!HeaderedSelectingItemsControl.HeaderProperty] = this[!CopyTextProperty] };
        copy.Click += (_, _) => _ = CopyAsync();
        var paste = new MenuItem { [!HeaderedSelectingItemsControl.HeaderProperty] = this[!PasteTextProperty] };
        paste.Click += (_, _) => _ = PasteAsync();
        ContextMenu = new ContextMenu { Items = { copy, paste } };
        AttachedToVisualTree += (_, _) => Dispatcher.UIThread.Post(() => Focus(), DispatcherPriority.Input);
    }

    public TerminalScreen? Screen
    {
        get => GetValue(ScreenProperty);
        set => SetValue(ScreenProperty, value);
    }

    public string CopyText
    {
        get => GetValue(CopyTextProperty);
        set => SetValue(CopyTextProperty, value);
    }

    public string PasteText
    {
        get => GetValue(PasteTextProperty);
        set => SetValue(PasteTextProperty, value);
    }

    private int Columns => (int)((Bounds.Width - (2 * Margins)) / MonospaceText.CellWidth);

    private int Rows => (int)((Bounds.Height - (2 * Margins)) / MonospaceText.CellHeight);

    public async Task CopyAsync()
    {
        if (GetSelection() is { } selection && Screen is { } screen && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(screen.GetText(selection.Start, selection.End));
            _selectionStart = null;
            InvalidateVisual();
        }
    }

    public async Task PasteAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && await clipboard.TryGetTextAsync() is { } text)
        {
            Type(text.ReplaceLineEndings("\n"));
        }
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Volatile.Write(ref _isRequested, 0);
        context.FillRectangle(s_background, new Rect(Bounds.Size));
        if (Screen is not { } screen)
        {
            return;
        }

        if (_cells.Length != screen.Width)
        {
            _cells = new TerminalCell[screen.Width];
        }

        int top = GetTopLine(screen);
        ((int Line, int Column) Start, (int Line, int Column) End)? selection = GetSelection();
        for (int row = 0; row < screen.Height; row++)
        {
            double y = Margins + (row * MonospaceText.CellHeight);
            int line = top + row;
            screen.CopyLine(line, _cells);
            if (selection is { } marked && line >= marked.Start.Line && line <= marked.End.Line)
            {
                int from = line == marked.Start.Line ? marked.Start.Column : 0;
                int to = line == marked.End.Line ? marked.End.Column : screen.Width;
                context.FillRectangle(s_selection, CellsAt(from, y, to - from));
            }

            DrawLine(context, y);
        }

        if (screen.IsCursorVisible && _scrolled == 0)
        {
            Rect cursor = CellsAt(screen.CursorLeft, Margins + (screen.CursorTop * MonospaceText.CellHeight), 1);
            if (IsFocused)
            {
                context.FillRectangle(s_cursor, cursor.WithWidth(2));
            }
            else
            {
                context.DrawRectangle(new ImmutablePen(s_cursor), cursor.Deflate(0.5));
            }
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        // Bounds are not set yet.
        Screen?.Resize(
            (int)((finalSize.Width - (2 * Margins)) / MonospaceText.CellWidth), (int)((finalSize.Height - (2 * Margins)) / MonospaceText.CellHeight));
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ScreenProperty)
        {
            (TerminalScreen? old, TerminalScreen? current) = change.GetOldAndNewValue<TerminalScreen?>();
            if (old is not null)
            {
                old.Changed -= RequestRender;
            }

            if (current is not null)
            {
                current.Changed += RequestRender;
            }

            _scrolled = 0;
            _selectionStart = null;
            InvalidateArrange();
            InvalidateVisual();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Screen = null;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Screen is not { } screen)
        {
            return;
        }

        switch (e.Key, e.KeyModifiers)
        {
            case (Key.C, KeyModifiers.Control | KeyModifiers.Shift):
                _ = CopyAsync();
                break;
            case (Key.V, KeyModifiers.Control | KeyModifiers.Shift):
            case (Key.Insert, KeyModifiers.Shift):
                _ = PasteAsync();
                break;
            case (Key.PageUp, KeyModifiers.Shift):
                Scroll(Math.Max(1, screen.Height - 1));
                break;
            case (Key.PageDown, KeyModifiers.Shift):
                Scroll(-Math.Max(1, screen.Height - 1));
                break;
            default:
                if (ConsoleKeys.FromKey(e.Key, e.KeyModifiers) is not { } key)
                {
                    return;
                }

                Press(screen, key);
                break;
        }

        e.Handled = true;
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (!e.Handled && e.Text is { } text)
        {
            Type(text);
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _selectionStart = _selectionEnd = GetPlace(e);
            e.Pointer.Capture(this);
            InvalidateVisual();
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this && _selectionStart is not null)
        {
            (int Line, int Column) place = GetPlace(e);
            if (place != _selectionEnd)
            {
                _selectionEnd = place;
                InvalidateVisual();
            }
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Scroll((int)(e.Delta.Y * WheelLines));
        e.Handled = true;
    }

    private static Rect CellsAt(int column, double y, int count) =>
        new(Margins + (column * MonospaceText.CellWidth), y, Math.Max(0, count) * MonospaceText.CellWidth, MonospaceText.CellHeight);

    /// <summary>Neighbours with the same colour are drawn together.</summary>
    private void DrawLine(DrawingContext context, double y)
    {
        for (int start = 0; start < _cells.Length;)
        {
            int end = start;
            _run.Clear();
            while (end < _cells.Length && _cells[end].ColorNumber == _cells[start].ColorNumber)
            {
                _run.Append(_cells[end++].Character);
            }

            MonospaceText.Draw(context, s_colors[_cells[start].ColorNumber & 15], _run.ToString(), Margins + (start * MonospaceText.CellWidth), y);
            start = end;
        }
    }

    private int GetTopLine(TerminalScreen screen)
    {
        int history = screen.HistoryCount;
        _scrolled = Math.Min(_scrolled, history);
        return history - _scrolled;
    }

    private void Scroll(int lines)
    {
        if (Screen is { } screen)
        {
            _scrolled = Math.Clamp(_scrolled + lines, 0, screen.HistoryCount);
            InvalidateVisual();
        }
    }

    private void Type(string text)
    {
        if (Screen is { } screen)
        {
            foreach (char character in text)
            {
                Press(screen, ConsoleKeys.FromCharacter(character));
            }
        }
    }

    /// <summary>Whoever types wants to see the line.</summary>
    private void Press(TerminalScreen screen, ConsoleKeyInfo key)
    {
        _scrolled = 0;
        _selectionStart = null;
        screen.Press(key);
    }

    private (int Line, int Column) GetPlace(PointerEventArgs args)
    {
        Point point = args.GetPosition(this);
        int row = Math.Clamp((int)((point.Y - Margins) / MonospaceText.CellHeight), 0, Math.Max(0, Rows - 1));
        int column = Math.Clamp((int)Math.Round((point.X - Margins) / MonospaceText.CellWidth), 0, Math.Max(0, Columns));
        return (Screen is { } screen ? GetTopLine(screen) + row : row, column);
    }

    private ((int Line, int Column) Start, (int Line, int Column) End)? GetSelection()
    {
        if (_selectionStart is not { } start || start == _selectionEnd)
        {
            return null;
        }

        return start.CompareTo(_selectionEnd) < 0 ? (start, _selectionEnd) : (_selectionEnd, start);
    }

    /// <summary>The shell writes on its own thread.</summary>
    private void RequestRender()
    {
        if (Interlocked.Exchange(ref _isRequested, 1) == 0)
        {
            Dispatcher.UIThread.Post(InvalidateVisual, DispatcherPriority.Background);
        }
    }
}
