using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using TheSailOS.Core.Applications.Sheets;
using TheSailOS.Desktop.Controls;

namespace TheSailOS.Desktop.Apps.Sheets;

/// <summary>
/// The cells of a sheet with the names of columns and rows. It is as large as the whole sheet and stands in a
/// <see cref="ScrollViewer"/>, but draws only what can be seen.
/// </summary>
public sealed class SheetGrid : Control
{
    public static readonly StyledProperty<SheetViewModel?> OwnerProperty = AvaloniaProperty.Register<SheetGrid, SheetViewModel?>(nameof(Owner));

    private const double RowHeight = 26;
    private const double Space = 6;
    private const int MinimumLetters = 9;
    private const int MaximumLetters = 32;
    private const int HeaderLetters = 4;

    /// <summary>Where each column begins, and the end of the last one.</summary>
    private readonly double[] _columns = new double[Sheet.ColumnCount + 1];
    private Rect _viewport;
    private bool _isSelecting;

    static SheetGrid()
    {
        AffectsRender<SheetGrid>(IsFocusedProperty);
        FocusableProperty.OverrideDefaultValue<SheetGrid>(true);
        FocusAdornerProperty.OverrideDefaultValue<SheetGrid>(null);
    }

    public SheetGrid()
    {
        MeasureColumns();
        EffectiveViewportChanged += (_, args) =>
        {
            _viewport = args.EffectiveViewport;
            InvalidateVisual();
        };
        ResourcesChanged += (_, _) => InvalidateVisual();
        ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    }

    /// <summary>Somebody types into a cell: the field for the text should get the keys.</summary>
    public event Action? EditRequested;

    public SheetViewModel? Owner
    {
        get => GetValue(OwnerProperty);
        set => SetValue(OwnerProperty, value);
    }

    private static double HeaderWidth => (HeaderLetters * MonospaceText.CellWidth) + (2 * Space);

    /// <summary>The place of a cell, for tests and for scrolling.</summary>
    internal Rect GetBounds(CellAddress cell) =>
        new(_columns[cell.Column], RowHeight * (cell.Row + 1), _columns[cell.Column + 1] - _columns[cell.Column], RowHeight);

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.FillRectangle(GetBrush("Sail.Surface"), new Rect(Bounds.Size));
        if (Owner is not { } owner)
        {
            return;
        }

        // The names stay at the edge while the cells move below them.
        double left = Math.Max(0, _viewport.X);
        double top = Math.Max(0, _viewport.Y);
        int firstRow = Math.Clamp((int)(top / RowHeight), 0, Sheet.RowCount - 1);
        int lastRow = Math.Clamp((int)(_viewport.Bottom / RowHeight), 0, Sheet.RowCount - 1);
        int firstColumn = FindColumn(left + HeaderWidth);
        int lastColumn = FindColumn(_viewport.Right);
        IBrush text = GetBrush("Sail.Text");
        IBrush muted = GetBrush("Sail.Muted");
        IBrush line = GetBrush("Sail.Raised");
        CellRange selection = owner.Selection;
        DrawSelection(context, selection);
        for (int row = firstRow; row <= lastRow; row++)
        {
            context.FillRectangle(line, new Rect(left, (RowHeight * (row + 2)) - 1, _viewport.Width, 1));
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                DrawCell(context, owner, new CellAddress(column, row), text);
            }
        }

        for (int column = firstColumn; column <= lastColumn; column++)
        {
            context.FillRectangle(line, new Rect(_columns[column + 1] - 1, top, 1, _viewport.Height));
        }

        DrawNames(context, selection, new Rect(left, top, _viewport.Width, _viewport.Height), (firstColumn, lastColumn), (firstRow, lastRow), text, muted);
    }

    protected override Size MeasureOverride(Size availableSize) => new(_columns[^1], RowHeight * (Sheet.RowCount + 1));

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == OwnerProperty)
        {
            (SheetViewModel? old, SheetViewModel? current) = change.GetOldAndNewValue<SheetViewModel?>();
            if (old is not null)
            {
                old.Changed -= ShowChange;
            }

            if (current is not null)
            {
                current.Changed += ShowChange;
            }

            ShowChange();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        if (Owner is not { } owner || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        CellAddress cell = CellAt(e.GetPosition(this));
        e.Pointer.Capture(this);
        e.Handled = true;
        if (owner.TryPointAt(cell))
        {
            // The keys stay in the field with the formula.
            EditRequested?.Invoke();
            return;
        }

        Focus();
        _isSelecting = true;
        owner.GoTo(cell, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        if (e.ClickCount == 2)
        {
            Edit(null);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (Owner is { } owner && e.Pointer.Captured == this)
        {
            CellAddress cell = CellAt(e.GetPosition(this));
            if (!owner.TryPointTo(cell) && _isSelecting && cell != owner.Cursor)
            {
                Focus();
                owner.GoTo(cell, extends: true);
            }
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
        _isSelecting = false;
        if (Owner is { IsEditing: true } owner)
        {
            owner.EndPointing();
            EditRequested?.Invoke();
        }
    }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnTextInput(e);
        if (!e.Handled && !string.IsNullOrEmpty(e.Text) && !char.IsControl(e.Text[0]))
        {
            Edit(e.Text);
            e.Handled = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnKeyDown(e);
        if (e.Handled || Owner is not { } owner || e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            return;
        }

        bool isShift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        bool isControl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        int page = Math.Max(1, (int)(_viewport.Height / RowHeight) - 2);
        Action<int, int, bool> move = isControl ? owner.Jump : owner.Move;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.Left:
                move(-1, 0, isShift);
                break;
            case Key.Right:
                move(1, 0, isShift);
                break;
            case Key.Up:
                move(0, -1, isShift);
                break;
            case Key.Down:
                move(0, 1, isShift);
                break;
            case Key.Tab:
                owner.Move(isShift ? -1 : 1, 0);
                break;
            case Key.PageUp:
                owner.Move(0, -page, isShift);
                break;
            case Key.PageDown:
                owner.Move(0, page, isShift);
                break;
            case Key.Home:
                owner.GoTo(isControl ? default : owner.Cursor with { Column = 0 }, isShift);
                break;
            case Key.Enter or Key.F2:
                Edit(null);
                break;
            case Key.Delete or Key.Back:
                owner.ClearSelection();
                break;
            case Key.A when isControl:
                owner.GoTo(default);
                owner.GoTo(new CellAddress(owner.Sheet.UsedCells.Select(cell => cell.Column).DefaultIfEmpty().Max(), owner.Sheet.UsedCells.Select(cell => cell.Row).DefaultIfEmpty().Max()), extends: true);
                break;
            case Key.C or Key.X when isControl:
                _ = CopyAsync(owner, isCut: e.Key == Key.X);
                break;
            case Key.V when isControl:
                _ = PasteAsync(owner);
                break;
            case Key.D when isControl:
                owner.Fill();
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    private void Edit(string? text)
    {
        Owner?.BeginEdit(text);
        EditRequested?.Invoke();
    }

    private async Task CopyAsync(SheetViewModel owner, bool isCut)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(owner.Copy());
            if (isCut)
            {
                owner.ClearSelection();
            }
        }
    }

    private async Task PasteAsync(SheetViewModel owner)
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard && await clipboard.TryGetTextAsync() is { } text)
        {
            owner.Paste(text);
        }
    }

    private void ShowChange()
    {
        if (MeasureColumns())
        {
            InvalidateMeasure();
        }

        InvalidateVisual();
        if (Owner is { } owner && _viewport.Width > 0)
        {
            // With the names, which would cover the cell otherwise.
            Rect cell = GetBounds(owner.Cursor);
            this.BringIntoView(new Rect(cell.X - HeaderWidth, cell.Y - RowHeight, cell.Width + HeaderWidth, cell.Height + RowHeight));
        }
    }

    /// <summary>Makes each column wide enough for what is in it.</summary>
    /// <returns>Whether one has changed.</returns>
    private bool MeasureColumns()
    {
        Span<int> letters = stackalloc int[Sheet.ColumnCount];
        letters.Fill(MinimumLetters);
        foreach (CellAddress cell in Owner?.Sheet.UsedCells ?? [])
        {
            letters[cell.Column] = Math.Min(MaximumLetters, Math.Max(letters[cell.Column], Owner!.Sheet.GetValue(cell).Text.Length));
        }

        bool isChanged = false;
        double position = HeaderWidth;
        for (int column = 0; column <= Sheet.ColumnCount; column++)
        {
            isChanged |= _columns[column] != position;
            _columns[column] = position;
            position += column < Sheet.ColumnCount ? (letters[column] * MonospaceText.CellWidth) + (2 * Space) : 0;
        }

        return isChanged;
    }

    private int FindColumn(double x)
    {
        int index = Array.BinarySearch(_columns, x);
        return Math.Clamp(index >= 0 ? index : ~index - 1, 0, Sheet.ColumnCount - 1);
    }

    private CellAddress CellAt(Point point) => new(FindColumn(point.X), Math.Clamp((int)(point.Y / RowHeight) - 1, 0, Sheet.RowCount - 1));

    private void DrawSelection(DrawingContext context, CellRange selection)
    {
        Rect area = GetBounds(selection.First).Union(GetBounds(selection.Last));
        context.FillRectangle(GetBrush("Sail.Selection"), area);
        Rect cursor = GetBounds(Owner!.Cursor);
        context.FillRectangle(GetBrush("Sail.Surface"), cursor);
        context.DrawRectangle(null, new Pen(GetBrush(IsFocused || Owner.IsEditing ? "Sail.Highlight" : "Sail.Muted"), 2), cursor.Deflate(1));
    }

    private void DrawCell(DrawingContext context, SheetViewModel owner, CellAddress cell, IBrush brush)
    {
        bool isEdited = owner.IsEditing && cell == owner.Cursor;
        SheetValue value = owner.Sheet.GetValue(cell);
        string shown = isEdited ? owner.EditText : value.Text;
        if (shown.Length == 0)
        {
            return;
        }

        Rect bounds = GetBounds(cell);
        int room = (int)((bounds.Width - (2 * Space) + 1) / MonospaceText.CellWidth);
        string line = shown.ReplaceLineEndings(" ");
        if (line.Length > room)
        {
            // Of a text that is typed the end is wanted; a number must not lose digits unnoticed.
            line = isEdited ? line[^room..] : value.Kind == SheetValueKind.Number ? new string('#', room) : line[..(room - 1)] + "…";
        }

        bool isRight = !isEdited && value.Kind is SheetValueKind.Number;
        double x = isRight ? bounds.Right - Space - (line.Length * MonospaceText.CellWidth) : bounds.X + Space;
        MonospaceText.Draw(context, value.IsError && !isEdited ? GetBrush("Sail.Danger") : brush, line, x, bounds.Y + ((RowHeight - MonospaceText.CellHeight) / 2));
    }

    private void DrawNames(
        DrawingContext context, CellRange selection, Rect view, (int First, int Last) columns, (int First, int Last) rows, IBrush text, IBrush muted)
    {
        IBrush back = GetBrush("Sail.Panel");
        double offset = (RowHeight - MonospaceText.CellHeight) / 2;
        context.FillRectangle(back, new Rect(view.X, view.Y, HeaderWidth, view.Height));
        for (int row = rows.First; row <= rows.Last; row++)
        {
            double y = RowHeight * (row + 1);
            string name = (row + 1).ToString(CultureInfo.InvariantCulture);
            bool isSelected = row >= selection.First.Row && row <= selection.Last.Row;
            MonospaceText.Draw(context, isSelected ? text : muted, name, view.X + HeaderWidth - Space - (name.Length * MonospaceText.CellWidth), y + offset);
        }

        context.FillRectangle(back, new Rect(view.X, view.Y, view.Width, RowHeight));
        using (context.PushClip(new Rect(view.X + HeaderWidth, view.Y, Math.Max(0, view.Width - HeaderWidth), RowHeight)))
        {
            for (int column = columns.First; column <= columns.Last; column++)
            {
                string name = CellAddress.GetColumnName(column);
                bool isSelected = column >= selection.First.Column && column <= selection.Last.Column;
                double middle = (_columns[column] + _columns[column + 1] - (name.Length * MonospaceText.CellWidth)) / 2;
                MonospaceText.Draw(context, isSelected ? text : muted, name, middle, view.Y + offset);
            }
        }
    }

    private IBrush GetBrush(string name) => this.TryFindResource(name, ActualThemeVariant, out object? found) && found is IBrush brush ? brush : Brushes.Gray;
}
