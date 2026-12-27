using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using TheSailOS.Core.Applications;
using TheSailOS.Core.Applications.Highlighting;
using TheSailOS.Desktop.Controls;

namespace TheSailOS.Desktop.Apps.Editor;

/// <summary>
/// Shows a <see cref="TextDocument"/> with colours and line numbers, and edits it. It is as large as the text and
/// stands in a <see cref="ScrollViewer"/>, but draws only the lines that can be seen.
/// </summary>
public sealed class CodeEditor : Control
{
    public static readonly StyledProperty<EditorViewModel?> EditorProperty = AvaloniaProperty.Register<CodeEditor, EditorViewModel?>(nameof(Editor));

    private const int TabWidth = 4;
    private const double Space = 12;

    /// <summary>The names of the colours in <c>Colors.axaml</c>, in the order of <see cref="TokenKind"/>.</summary>
    private static readonly string[] s_tokenBrushes =
        ["Sail.Code.Keyword", "Sail.Code.Name", "Sail.Code.Quoted", "Sail.Code.Number", "Sail.Code.Comment", "Sail.Code.Heading"];

    private Rect _viewport;

    static CodeEditor()
    {
        AffectsRender<CodeEditor>(IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<CodeEditor>(true);
    }

    public CodeEditor()
    {
        Cursor = new Cursor(StandardCursorType.Ibeam);
        EffectiveViewportChanged += (_, args) =>
        {
            _viewport = args.EffectiveViewport;
            InvalidateVisual();
        };
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
        ResourcesChanged += (_, _) => InvalidateVisual();
    }

    public EditorViewModel? Editor
    {
        get => GetValue(EditorProperty);
        set => SetValue(EditorProperty, value);
    }

    private TextDocument? Document => Editor?.Document;

    /// <summary>The room for the line numbers.</summary>
    private double TextLeft => ((Math.Max(3, (Document?.Lines.Count ?? 0).ToString(CultureInfo.InvariantCulture).Length) + 1) * MonospaceText.CellWidth) + Space;

    private int VisibleRows => Math.Max(1, (int)(_viewport.Height / MonospaceText.CellHeight));

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Without a background the mouse would only find the letters.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Editor is not { Document: { } document, Highlighted: { } highlighted })
        {
            return;
        }

        IBrush text = GetBrush("Sail.Text");
        IBrush muted = GetBrush("Sail.Muted");
        IBrush selection = GetBrush("Sail.Selection");
        double left = TextLeft;
        int first = Math.Clamp((int)(_viewport.Top / MonospaceText.CellHeight), 0, document.Lines.Count - 1);
        int last = Math.Min(document.Lines.Count - 1, (int)(_viewport.Bottom / MonospaceText.CellHeight));
        for (int row = first; row <= last; row++)
        {
            double y = row * MonospaceText.CellHeight;
            string line = document.Lines[row];
            if (row == document.Row && !document.HasSelection)
            {
                context.FillRectangle(GetBrush("Sail.Panel"), new Rect(0, y, Bounds.Width, MonospaceText.CellHeight));
            }

            string number = (row + 1).ToString(CultureInfo.InvariantCulture);
            MonospaceText.Draw(context, muted, number, left - Space - (number.Length * MonospaceText.CellWidth), y);
            if (document.HasSelection && row >= document.SelectionStart.Row && row <= document.SelectionEnd.Row)
            {
                int from = row == document.SelectionStart.Row ? document.SelectionStart.Column : 0;

                // The end of a line is selected too if the selection goes on.
                int to = row == document.SelectionEnd.Row ? document.SelectionEnd.Column : line.Length + 1;
                context.FillRectangle(
                    selection, new Rect(left + (from * MonospaceText.CellWidth), y, (to - from) * MonospaceText.CellWidth, MonospaceText.CellHeight));
            }

            DrawLine(context, line, highlighted.GetTokens(row), text, left, y);
        }

        if (IsFocused)
        {
            context.FillRectangle(
                GetBrush("Sail.Highlight"),
                new Rect(left + (document.Column * MonospaceText.CellWidth) - 1, document.Row * MonospaceText.CellHeight, 2, MonospaceText.CellHeight));
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        Document is { } document
            ? new Size(TextLeft + ((document.Lines.Max(line => line.Length) + 2) * MonospaceText.CellWidth), document.Lines.Count * MonospaceText.CellHeight)
            : default;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EditorProperty)
        {
            (EditorViewModel? old, EditorViewModel? current) = change.GetOldAndNewValue<EditorViewModel?>();
            if (old is not null)
            {
                old.Edited -= ShowChange;
            }

            if (current is not null)
            {
                current.Edited += ShowChange;
            }

            ShowChange();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || Document is not { } document)
        {
            return;
        }

        bool isShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool isControl = e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        switch (e.Key)
        {
            case Key.Left:
                document.MoveLeft(isShift, isControl);
                break;
            case Key.Right:
                document.MoveRight(isShift, isControl);
                break;
            case Key.Up:
                document.MoveTo(document.Row - 1, document.Column, isShift);
                break;
            case Key.Down:
                document.MoveTo(document.Row + 1, document.Column, isShift);
                break;
            case Key.PageUp:
                document.MoveTo(document.Row - VisibleRows, document.Column, isShift);
                break;
            case Key.PageDown:
                document.MoveTo(document.Row + VisibleRows, document.Column, isShift);
                break;
            case Key.Home:
                document.MoveTo(isControl ? 0 : document.Row, 0, isShift);
                break;
            case Key.End:
                document.MoveTo(isControl ? int.MaxValue : document.Row, int.MaxValue, isShift);
                break;
            case Key.Enter:
                document.InsertLineEnd(keepsIndent: true);
                break;
            case Key.Back:
                document.DeleteBack();
                break;
            case Key.Delete:
                document.Delete();
                break;
            case Key.Tab when isShift || document.SelectionStart.Row != document.SelectionEnd.Row:
                document.Indent(TabWidth, isOut: isShift);
                break;
            case Key.Tab when !isControl:
                document.Insert(new string(' ', TabWidth - (document.SelectionStart.Column % TabWidth)));
                break;
            case Key.A when isControl:
                document.SelectAll();
                break;
            case Key.C when isControl:
                _ = CopyAsync();
                break;
            case Key.X when isControl:
                _ = CutAsync();
                break;
            case Key.V when isControl:
                _ = PasteAsync();
                break;
            case Key.Z when isControl && !isShift:
                document.Undo();
                break;
            case Key.Y when isControl:
            case Key.Z when isControl:
                document.Redo();
                break;
            case Key.K when isControl:
                document.DeleteLine();
                break;
            default:
                return;
        }

        Editor?.NoteEdit();
        e.Handled = true;
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        if (!e.Handled && e.Text is { Length: > 0 } text && Document is { } document)
        {
            document.Insert(text);
            Editor?.NoteEdit();
            e.Handled = true;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (Document is { } document && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            TextPosition place = GetPlace(e);
            if (e.ClickCount == 2)
            {
                document.SelectWord(place.Row, place.Column);
            }
            else
            {
                document.MoveTo(place.Row, place.Column, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                e.Pointer.Capture(this);
            }

            Editor?.NoteEdit();
            e.Handled = true;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this && Document is { } document && GetPlace(e) is var place && place != document.Cursor)
        {
            document.MoveTo(place.Row, place.Column, isSelecting: true);
            Editor?.NoteEdit();
        }
    }

    /// <summary>The coloured parts, and between them the rest of the line.</summary>
    private void DrawLine(DrawingContext context, string line, IReadOnlyList<Token> tokens, IBrush text, double left, double y)
    {
        int end = 0;
        foreach (Token token in tokens)
        {
            Draw(end, token.Start, text);
            end = token.Start + token.Length;
            Draw(token.Start, end, GetBrush(s_tokenBrushes[(int)token.Kind]));
        }

        Draw(end, line.Length, text);

        void Draw(int from, int to, IBrush brush) =>
            MonospaceText.Draw(context, brush, line[from..to], left + (from * MonospaceText.CellWidth), y);
    }

    private IBrush GetBrush(string key) => this.TryFindResource(key, ActualThemeVariant, out object? value) && value is IBrush brush ? brush : Brushes.Gray;

    private TextPosition GetPlace(PointerEventArgs args)
    {
        Point point = args.GetPosition(this);
        return new TextPosition(
            Math.Clamp((int)(point.Y / MonospaceText.CellHeight), 0, Math.Max(0, (Document?.Lines.Count ?? 1) - 1)),
            Math.Max(0, (int)Math.Round((point.X - TextLeft) / MonospaceText.CellWidth)));
    }

    /// <summary>After every change of the text or the cursor.</summary>
    private void ShowChange()
    {
        InvalidateMeasure();
        InvalidateVisual();
        if (Document is { } document)
        {
            double x = TextLeft + (document.Column * MonospaceText.CellWidth);

            // Some room to the left, so that the start of the line comes back into sight.
            double left = Math.Max(0, x - TextLeft - (4 * MonospaceText.CellWidth));
            this.BringIntoView(new Rect(left, document.Row * MonospaceText.CellHeight, x - left + (2 * MonospaceText.CellWidth), MonospaceText.CellHeight));
        }
    }

    private async Task CopyAsync()
    {
        if (Document is { HasSelection: true } document && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(document.SelectedText);
        }
    }

    private async Task CutAsync()
    {
        if (Document is { HasSelection: true } document)
        {
            await CopyAsync();
            document.Delete();
            Editor?.NoteEdit();
        }
    }

    private async Task PasteAsync()
    {
        if (Document is { } document && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && await clipboard.TryGetTextAsync() is { } text)
        {
            document.Insert(text);
            Editor?.NoteEdit();
        }
    }
}
