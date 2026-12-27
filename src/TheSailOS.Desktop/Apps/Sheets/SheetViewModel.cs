using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TheSailOS.Core.Applications;
using TheSailOS.Core.Applications.Sheets;
using TheSailOS.Core.Storage;
using TheSailOS.Desktop.Apps.Common;
using TheSailOS.Desktop.Localization;
using TheSailOS.Desktop.Shell;

namespace TheSailOS.Desktop.Apps.Sheets;

/// <summary>A table with formulas, kept as a CSV file.</summary>
public sealed partial class SheetViewModel(DesktopViewModel desktop) : DocumentViewModel(desktop, "sheets", MaximumFileSize, ".csv")
{
    private const int MaximumFileSize = 2 * 1024 * 1024;

    /// <summary>After one of these a click on a cell writes its name into the formula.</summary>
    private const string SignsBeforeCells = "=+-*/^&(,;:<>";

    private CellAddress _anchor;

    /// <summary>What was copied last, so that formulas can follow to their new place.</summary>
    private (CellRange Range, string Text)? _copied;

    /// <summary>The place in <see cref="EditText"/> of a cell that was clicked, while the mouse is still choosing.</summary>
    private int _referenceStart = -1;
    private CellAddress _pointedFrom;
    private bool _isShowing;

    /// <summary>Raised when the cells, the selection or the typed text have changed.</summary>
    public event Action? Changed;

    public Sheet Sheet { get; private set; } = new();

    /// <summary>The cell in which somebody types.</summary>
    public CellAddress Cursor { get; private set; }

    public CellRange Selection => new(_anchor, Cursor);

    public string CursorText => Cursor.ToString();

    /// <summary>What stands in the field above the cells.</summary>
    [ObservableProperty]
    public partial string EditText { get; set; } = "";

    /// <summary>Whether the text of the cell is being changed.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    /// <summary>About the numbers in the selection, if there is more than one.</summary>
    public string StatusText
    {
        get
        {
            double[] numbers = Selection.Count == 1 ? [] :
            [
                .. Sheet.UsedCells.Where(Selection.Contains).Select(Sheet.GetValue).Where(value => value.Kind == SheetValueKind.Number).Select(value => value.Number),
            ];
            return numbers.Length < 2 ? Selection.ToString() : TextSet.Format(
                Texts.SelectionSum, SheetValue.Of(numbers.Sum()).Text, SheetValue.Of(numbers.Average()).Text, numbers.Length);
        }
    }

    public bool CanUndo => Sheet.CanUndo;

    public bool CanRedo => Sheet.CanRedo;

    protected override bool IsChanged => Sheet.IsChanged;

    /// <summary>Goes to a cell. A text that is being typed is finished first.</summary>
    /// <param name="cell">The cell; outside of the sheet the nearest one counts.</param>
    /// <param name="extends">Whether the selection grows to it.</param>
    public void GoTo(CellAddress cell, bool extends = false)
    {
        Commit();
        Cursor = new CellAddress(Math.Clamp(cell.Column, 0, Sheet.ColumnCount - 1), Math.Clamp(cell.Row, 0, Sheet.RowCount - 1));
        _anchor = extends ? _anchor : Cursor;
        ShowText();
    }

    public void Move(int columns, int rows, bool extends = false) =>
        GoTo(new CellAddress(Cursor.Column + columns, Cursor.Row + rows), extends);

    /// <summary>Goes to the next edge between empty and used cells, as Ctrl and an arrow do.</summary>
    public void Jump(int columns, int rows, bool extends = false)
    {
        CellAddress cell = Cursor;
        bool IsUsed(CellAddress place) => Sheet.GetText(place).Length > 0;
        CellAddress Next(CellAddress place) => new(place.Column + columns, place.Row + rows);
        bool isInside = IsUsed(cell) && IsUsed(Next(cell));
        while (Sheet.Contains(Next(cell)))
        {
            cell = Next(cell);
            if (isInside ? !IsUsed(Next(cell)) : IsUsed(cell))
            {
                break;
            }
        }

        GoTo(cell, extends);
    }

    /// <summary>Begins to type. The old text goes unless somebody wants to change it.</summary>
    /// <param name="text">The first letter, or <see langword="null"/> to keep the old text.</param>
    public void BeginEdit(string? text)
    {
        EditText = text ?? Sheet.GetText(Cursor);
        IsEditing = true;
        Changed?.Invoke();
    }

    /// <summary>Writes the typed text into the cell.</summary>
    public void Commit()
    {
        _referenceStart = -1;
        if (IsEditing)
        {
            IsEditing = false;
            Sheet.SetText(Cursor, EditText);
            NoteEdit();
        }
    }

    public void CancelEdit()
    {
        IsEditing = false;
        ShowText();
    }

    /// <summary>A click on a cell while a formula is typed writes the name of the cell.</summary>
    /// <returns>Whether the click was meant for the formula.</returns>
    public bool TryPointAt(CellAddress cell)
    {
        if (!IsEditing || !EditText.StartsWith('=') || !SignsBeforeCells.Contains(EditText[^1], StringComparison.Ordinal))
        {
            return false;
        }

        _referenceStart = EditText.Length;
        _pointedFrom = cell;
        EditText += cell;
        return true;
    }

    /// <summary>The mouse goes on to another cell: a range.</summary>
    /// <returns>Whether a formula is being pointed at.</returns>
    public bool TryPointTo(CellAddress cell)
    {
        if (_referenceStart < 0)
        {
            return false;
        }

        EditText = EditText[.._referenceStart] + new CellRange(_pointedFrom, cell);
        return true;
    }

    public void EndPointing() => _referenceStart = -1;

    /// <summary>The selection as a text for other programs.</summary>
    public string Copy()
    {
        CellRange range = Selection;
        string text = CsvText.Format(
        [
            .. range.Cells.Chunk(range.Last.Column - range.First.Column + 1).Select(row => (IReadOnlyList<string>)[.. row.Select(cell => Sheet.GetValue(cell).Text)]),
        ], '\t');
        _copied = (range, text);
        return text;
    }

    /// <summary>Puts a text into the cells from the cursor on. What was copied here keeps its formulas.</summary>
    public void Paste(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Commit();
        CellAddress target = Selection.First;
        if (_copied is { } copied && copied.Text == text)
        {
            Sheet.Copy(copied.Range, target);
        }
        else
        {
            Sheet.SetTexts([.. CsvText.Parse(text).Index().SelectMany(row => row.Item.Index()
                .Select(field => (new CellAddress(target.Column + field.Index, target.Row + row.Index), field.Item)))]);
        }

        NoteEdit();
    }

    [RelayCommand]
    public void ClearSelection() => Change(() => Sheet.Clear(Selection));

    [RelayCommand]
    public void Undo() => Change(Sheet.Undo);

    [RelayCommand]
    public void Redo() => Change(Sheet.Redo);

    [RelayCommand]
    public void Fill() => Change(() => Sheet.Fill(Selection));

    [RelayCommand]
    public void SortUp() => Change(() => Sheet.Sort(Selection, isDescending: false));

    [RelayCommand]
    public void SortDown() => Change(() => Sheet.Sort(Selection, isDescending: true));

    /// <summary>Begins a sum of the numbers above the cursor, or below the selection.</summary>
    [RelayCommand]
    public void AddSum()
    {
        CellRange range = Selection;
        if (range.Count > 1)
        {
            GoTo(new CellAddress(range.First.Column, range.Last.Row + 1));
            Sheet.SetText(Cursor, $"=SUM({new CellRange(range.First, range.Last with { Column = range.First.Column })})");
            NoteEdit();
            return;
        }

        int first = Cursor.Row;
        while (first > 0 && Sheet.GetValue(Cursor with { Row = first - 1 }).Kind == SheetValueKind.Number)
        {
            first--;
        }

        if (first < Cursor.Row)
        {
            Sheet.SetText(Cursor, $"=SUM({new CellRange(Cursor with { Row = first }, Cursor with { Row = Cursor.Row - 1 })})");
            NoteEdit();
        }
        else
        {
            BeginEdit("=SUM(");
        }
    }

    protected override bool IsWanted(FileEntry entry) => entry.Name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);

    protected override void ShowNew() => Show(new Sheet());

    protected override Action Read(SailPath path, byte[] contents)
    {
        var sheet = new Sheet(CsvText.Parse(TextFiles.Decode(contents)));
        return () => Show(sheet);
    }

    protected override (Func<byte[]> Write, Action MarkSaved) PrepareSave()
    {
        Commit();
        Sheet sheet = Sheet;
        IReadOnlyList<IReadOnlyList<string>> rows = sheet.ToRows();
        return (() => Encoding.UTF8.GetBytes(CsvText.Format(rows)), sheet.MarkSaved);
    }

    partial void OnEditTextChanged(string value)
    {
        // Whoever types into the field changes the cell, however the field got the keys.
        IsEditing |= !_isShowing;
        Changed?.Invoke();
    }

    private void Show(Sheet sheet)
    {
        IsEditing = false;
        Sheet = sheet;
        _copied = null;
        Cursor = _anchor = default;
        NoteEdit();
    }

    private void Change(Action change)
    {
        Commit();
        change();
        NoteEdit();
    }

    private void NoteEdit()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        NoteChange();
        ShowText();
    }

    private void ShowText()
    {
        _isShowing = true;
        EditText = Sheet.GetText(Cursor);
        _isShowing = false;
        OnPropertyChanged(nameof(CursorText));
        OnPropertyChanged(nameof(StatusText));
        Changed?.Invoke();
    }
}
