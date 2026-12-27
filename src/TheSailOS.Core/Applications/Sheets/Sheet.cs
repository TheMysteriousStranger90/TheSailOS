namespace TheSailOS.Core.Applications.Sheets;

/// <summary>A table with formulas. Whatever changes, everything that depends on it is calculated again at once.</summary>
public sealed class Sheet
{
    public const int ColumnCount = 52;
    public const int RowCount = 999;

    private const int MaximumUndo = 200;
    private const int MaximumText = 4000;

    private readonly Dictionary<CellAddress, (string Text, Formula? Formula)> _cells = [];
    private readonly Dictionary<CellAddress, SheetValue> _values = [];
    private readonly List<(CellAddress Cell, string Text)[]> _undo = [];
    private readonly List<(CellAddress Cell, string Text)[]> _redo = [];

    public Sheet()
    {
    }

    /// <param name="rows">The texts of the cells, row by row.</param>
    /// <exception cref="InvalidDataException">There is more than fits.</exception>
    public Sheet(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows.Count > RowCount || rows.Any(row => row.Count > ColumnCount))
        {
            throw new InvalidDataException($"A sheet has at most {ColumnCount} columns and {RowCount} rows.");
        }

        foreach ((int row, IReadOnlyList<string> texts) in rows.Index())
        {
            foreach ((int column, string text) in texts.Index())
            {
                Put(new CellAddress(column, row), text);
            }
        }

        Calculate();
    }

    public static IReadOnlyList<string> Functions => FormulaEvaluator.Functions;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>Whether something is not saved.</summary>
    public bool IsChanged { get; private set; }

    /// <summary>All cells with something in them.</summary>
    public IReadOnlyCollection<CellAddress> UsedCells => _cells.Keys;

    public static bool Contains(CellAddress cell) => cell is { Column: >= 0 and < ColumnCount, Row: >= 0 and < RowCount };

    /// <summary>What was typed into a cell.</summary>
    public string GetText(CellAddress cell) => _cells.TryGetValue(cell, out (string Text, Formula? Formula) content) ? content.Text : "";

    /// <summary>What a cell shows.</summary>
    public SheetValue GetValue(CellAddress cell) => _values.GetValueOrDefault(cell);

    public void SetText(CellAddress cell, string text) => SetTexts([(cell, text)]);

    /// <summary>Changes cells in one step. What lies outside of the sheet is left out.</summary>
    public void SetTexts(IEnumerable<(CellAddress Cell, string Text)> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        (CellAddress Cell, string Text)[] real = [.. changes.Where(change => Contains(change.Cell) && GetText(change.Cell) != change.Text)];
        if (real.Length > 0)
        {
            _undo.Add(Exchange(real));
            _redo.Clear();
            if (_undo.Count > MaximumUndo)
            {
                _undo.RemoveAt(0);
            }
        }
    }

    public void Clear(CellRange range) => SetTexts([.. GetUsed(range).Select(cell => (cell, ""))]);

    public void Undo() => Move(_undo, _redo);

    public void Redo() => Move(_redo, _undo);

    /// <summary>Copies cells to another place. Their formulas then mean the cells at the same distance.</summary>
    public void Copy(CellRange source, CellAddress target)
    {
        int columns = target.Column - source.First.Column;
        int rows = target.Row - source.First.Row;
        SetTexts([.. source.Cells.Select(cell => (new CellAddress(cell.Column + columns, cell.Row + rows), Formula.Shift(GetText(cell), columns, rows)))]);
    }

    /// <summary>Fills a range with its first row or, if it has only one, with its first column.</summary>
    public void Fill(CellRange range)
    {
        bool isDown = range.Last.Row > range.First.Row;
        SetTexts(
        [
            .. range.Cells.Select(cell =>
            {
                CellAddress source = isDown ? cell with { Row = range.First.Row } : cell with { Column = range.First.Column };
                return (cell, Formula.Shift(GetText(source), cell.Column - source.Column, cell.Row - source.Row));
            }),
        ]);
    }

    /// <summary>Sorts whole rows of a range by its first column, numbers before texts and empty ones at the end.</summary>
    public void Sort(CellRange range, bool isDescending)
    {
        int[] rows = [.. Enumerable.Range(range.First.Row, range.Last.Row - range.First.Row + 1)];
        IOrderedEnumerable<int> sorted = rows.OrderBy(row => GetValue(new CellAddress(range.First.Column, row)).Kind == SheetValueKind.Empty);
        var order = Comparer<SheetValue>.Create(static (left, right) =>
            (left.Kind == SheetValueKind.Text, right.Kind == SheetValueKind.Text) switch
            {
                (true, true) => string.Compare(left.Text, right.Text, StringComparison.OrdinalIgnoreCase),
                (true, false) => 1,
                (false, true) => -1,
                _ => left.Number.CompareTo(right.Number),
            });
        SheetValue Key(int row) => GetValue(new CellAddress(range.First.Column, row));
        int[] result = [.. isDescending ? sorted.ThenByDescending(Key, order) : sorted.ThenBy(Key, order)];
        SetTexts(
        [
            .. rows.Zip(result).SelectMany(pair => Enumerable.Range(range.First.Column, range.Last.Column - range.First.Column + 1)
                .Select(column => (new CellAddress(column, pair.First), Formula.Shift(GetText(new CellAddress(column, pair.Second)), 0, pair.First - pair.Second)))),
        ]);
    }

    /// <summary>The texts of the cells, row by row, up to the last ones in use.</summary>
    public IReadOnlyList<IReadOnlyList<string>> ToRows()
    {
        int rows = _cells.Count == 0 ? 0 : _cells.Keys.Max(cell => cell.Row) + 1;
        int columns = _cells.Count == 0 ? 0 : _cells.Keys.Max(cell => cell.Column) + 1;
        return [.. Enumerable.Range(0, rows).Select(row => (IReadOnlyList<string>)[.. Enumerable.Range(0, columns).Select(column => GetText(new CellAddress(column, row)))])];
    }

    public void MarkSaved() => IsChanged = false;

    private void Move(List<(CellAddress Cell, string Text)[]> from, List<(CellAddress Cell, string Text)[]> to)
    {
        if (from.Count > 0)
        {
            to.Add(Exchange(from[^1]));
            from.RemoveAt(from.Count - 1);
        }
    }

    /// <returns>What stood there before.</returns>
    private (CellAddress Cell, string Text)[] Exchange((CellAddress Cell, string Text)[] changes)
    {
        (CellAddress Cell, string Text)[] before = [.. changes.Select(change => (change.Cell, GetText(change.Cell)))];
        foreach ((CellAddress cell, string text) in changes)
        {
            Put(cell, text);
        }

        IsChanged = true;
        Calculate();
        return before;
    }

    private void Put(CellAddress cell, string text)
    {
        text = text.Length > MaximumText ? text[..MaximumText] : text;
        if (text.Trim().Length == 0)
        {
            _cells.Remove(cell);
        }
        else
        {
            _cells[cell] = (text, text.StartsWith('=') && text.Length > 1 ? Formula.Parse(text) : null);
        }
    }

    /// <summary>The cells of a range that are not empty, row by row.</summary>
    private IEnumerable<CellAddress> GetUsed(CellRange range) =>
        range.Count <= _cells.Count
            ? range.Cells.Where(_cells.ContainsKey)
            : _cells.Keys.Where(range.Contains).OrderBy(cell => cell.Row).ThenBy(cell => cell.Column);

    private void Calculate()
    {
        _values.Clear();
        var formulas = new Dictionary<CellAddress, Formula>();
        foreach ((CellAddress cell, (string text, Formula? formula)) in _cells)
        {
            if (formula is null)
            {
                _values[cell] = SheetValue.Parse(text);
            }
            else
            {
                formulas.Add(cell, formula);
            }
        }

        var evaluator = new FormulaEvaluator(GetValue, range => GetUsed(range).Select(GetValue));
        foreach ((CellAddress cell, bool isInCycle) in Order(formulas))
        {
            _values[cell] = isInCycle ? SheetValue.Of(SheetError.Cycle) : evaluator.Evaluate(formulas[cell].Root);
        }
    }

    /// <summary>
    /// Puts each formula behind those it needs. Without recursion, because a column in which each cell needs the one above
    /// may be a thousand cells long.
    /// </summary>
    private static List<(CellAddress Cell, bool IsInCycle)> Order(Dictionary<CellAddress, Formula> formulas)
    {
        var order = new List<(CellAddress, bool)>(formulas.Count);
        var cycles = new HashSet<CellAddress>();
        var depths = new Dictionary<CellAddress, int>();
        var done = new HashSet<CellAddress>();
        var path = new List<(CellAddress Cell, IEnumerator<CellAddress> Needed)>();
        foreach (CellAddress start in formulas.Keys)
        {
            Enter(start);
            while (path.Count > 0)
            {
                (CellAddress cell, IEnumerator<CellAddress> needed) = path[^1];
                if (needed.MoveNext())
                {
                    Enter(needed.Current);
                    continue;
                }

                needed.Dispose();
                path.RemoveAt(path.Count - 1);
                depths.Remove(cell);
                done.Add(cell);
                order.Add((cell, cycles.Contains(cell)));
            }
        }

        return order;

        void Enter(CellAddress cell)
        {
            if (done.Contains(cell))
            {
                return;
            }

            if (depths.TryGetValue(cell, out int depth))
            {
                // It is needed by something that it needs itself.
                cycles.UnionWith(path.Skip(depth).Select(entry => entry.Cell));
                return;
            }

            depths.Add(cell, path.Count);
            path.Add((cell, formulas[cell].References.SelectMany(Needed).GetEnumerator()));
        }

        IEnumerable<CellAddress> Needed(CellRange range) =>
            range.Count <= formulas.Count ? range.Cells.Where(formulas.ContainsKey) : formulas.Keys.Where(range.Contains);
    }
}
