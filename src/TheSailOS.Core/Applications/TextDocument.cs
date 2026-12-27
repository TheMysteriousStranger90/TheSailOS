namespace TheSailOS.Core.Applications;

/// <summary>A text being edited: lines, a cursor, a selection, and what is needed to undo the changes.</summary>
public sealed class TextDocument
{
    /// <summary>Undo keeps the removed texts, so there has to be an end.</summary>
    private const int MaximumEdits = 1000;

    private readonly List<string> _lines;
    private readonly List<Edit> _undo = [];
    private readonly Stack<Edit> _redo = [];

    /// <summary>The last change that was in the file when it was saved, or <see langword="null"/> for none.</summary>
    private Edit? _saved;
    private bool _isSavedStateLost;
    private bool _canJoin;

    public TextDocument(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _lines = [.. SplitLines(text)];
    }

    /// <summary>Raised with the first line that is different now.</summary>
    public event Action<int>? Changed;

    public IReadOnlyList<string> Lines => _lines;

    public TextPosition Cursor { get; private set; }

    public int Row => Cursor.Row;

    public int Column => Cursor.Column;

    /// <summary>Where the selection began. It reaches from here to the cursor.</summary>
    public TextPosition Anchor { get; private set; }

    public bool HasSelection => Anchor != Cursor;

    public TextPosition SelectionStart => Anchor < Cursor ? Anchor : Cursor;

    public TextPosition SelectionEnd => Anchor < Cursor ? Cursor : Anchor;

    public string SelectedText => GetText(SelectionStart, SelectionEnd);

    public bool IsChanged => _isSavedStateLost || _undo.LastOrDefault() != _saved;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>The whole text with Unix line ends.</summary>
    public string Text => string.Join('\n', _lines);

    public void MarkSaved()
    {
        _saved = _undo.LastOrDefault();
        _isSavedStateLost = false;
        _canJoin = false;
    }

    /// <summary>Moves the cursor, but not out of the text.</summary>
    /// <param name="row">The line.</param>
    /// <param name="column">The place in it.</param>
    /// <param name="isSelecting">The selection grows with it instead of ending.</param>
    public void MoveTo(int row, int column, bool isSelecting = false)
    {
        row = Math.Clamp(row, 0, _lines.Count - 1);
        SetCursor(new TextPosition(row, Math.Clamp(column, 0, _lines[row].Length)), isSelecting);
        _canJoin = false;
    }

    public void MoveLeft(bool isSelecting = false, bool isWord = false)
    {
        TextPosition target = HasSelection && !isSelecting ? SelectionStart : isWord ? FindWordStart(Cursor) : Before(Cursor);
        MoveTo(target.Row, target.Column, isSelecting);
    }

    public void MoveRight(bool isSelecting = false, bool isWord = false)
    {
        TextPosition target = HasSelection && !isSelecting ? SelectionEnd : isWord ? FindWordEnd(Cursor) : After(Cursor);
        MoveTo(target.Row, target.Column, isSelecting);
    }

    public void SelectAll()
    {
        MoveTo(0, 0);
        MoveTo(int.MaxValue, int.MaxValue, isSelecting: true);
    }

    /// <summary>Selects the word at a place, for a double click.</summary>
    public void SelectWord(int row, int column)
    {
        MoveTo(row, column);
        string line = _lines[Row];
        int start = Column;
        int end = Column;
        while (start > 0 && IsWordCharacter(line[start - 1]))
        {
            start--;
        }

        while (end < line.Length && IsWordCharacter(line[end]))
        {
            end++;
        }

        MoveTo(Row, start);
        MoveTo(Row, end, isSelecting: true);
    }

    public void Insert(char character) => Insert(character.ToString());

    /// <summary>Puts text at the cursor, in place of the selection.</summary>
    public void Insert(string text) => Replace(SelectionStart, SelectionEnd, text);

    /// <param name="keepsIndent">The new line begins with the same spaces as this one.</param>
    public void InsertLineEnd(bool keepsIndent = false)
    {
        string line = _lines[SelectionStart.Row];
        int indent = keepsIndent ? Math.Min(line.Length - line.TrimStart(' ', '\t').Length, SelectionStart.Column) : 0;
        Insert("\n" + line[..indent]);
    }

    /// <summary>Removes the selection, or the character before the cursor, or the line end at the start of a line.</summary>
    public void DeleteBack() => Replace(HasSelection ? SelectionStart : Before(Cursor), SelectionEnd, "");

    /// <summary>Removes the selection, or the character at the cursor, or the line end at the end of a line.</summary>
    public void Delete() => Replace(SelectionStart, HasSelection ? SelectionEnd : After(Cursor), "");

    public void DeleteLine()
    {
        TextPosition place = Cursor;
        bool isLast = Row == _lines.Count - 1;
        TextPosition start = isLast && Row > 0 ? new TextPosition(Row - 1, _lines[Row - 1].Length) : new TextPosition(Row, 0);
        TextPosition end = isLast ? new TextPosition(Row, _lines[Row].Length) : new TextPosition(Row + 1, 0);
        Replace(start, end, "");
        MoveTo(place.Row, place.Column);
    }

    /// <summary>Moves the selected lines, or the one of the cursor, to the right or to the left.</summary>
    /// <param name="width">So many spaces.</param>
    /// <param name="isOut">To the left, as far as there are spaces.</param>
    public void Indent(int width, bool isOut)
    {
        TextPosition start = SelectionStart;
        TextPosition end = SelectionEnd;

        // A selection that ends before the first character of a line does not mean that line.
        int last = end.Column == 0 && end.Row > start.Row ? end.Row - 1 : end.Row;
        string[] lines = new string[last - start.Row + 1];
        for (int i = 0; i < lines.Length; i++)
        {
            string line = _lines[start.Row + i];
            int spaces = Math.Min(width, line.Length - line.TrimStart(' ').Length);
            lines[i] = isOut ? line[spaces..] : line.Length == 0 ? line : new string(' ', width) + line;
        }

        Replace(new TextPosition(start.Row, 0), new TextPosition(last, _lines[last].Length), string.Join('\n', lines));
        MoveTo(start.Row, 0);
        MoveTo(last, int.MaxValue, isSelecting: true);
    }

    public void Undo()
    {
        if (_undo.Count > 0)
        {
            Edit edit = _undo[^1];
            _undo.RemoveAt(_undo.Count - 1);
            Exchange(edit.Start, EndOf(edit.Start, edit.Inserted), edit.Removed);
            _redo.Push(edit);
            MoveTo(edit.CursorBefore.Row, edit.CursorBefore.Column);
        }
    }

    public void Redo()
    {
        if (_redo.TryPop(out Edit? edit))
        {
            Exchange(edit.Start, EndOf(edit.Start, edit.Removed), edit.Inserted);
            _undo.Add(edit);
            TextPosition end = EndOf(edit.Start, edit.Inserted);
            MoveTo(end.Row, end.Column);
        }
    }

    /// <summary>Goes to the next place with a text, from the top again if there is none below.</summary>
    public bool FindNext(string text)
    {
        if (Find(text, new TextPosition(Row, Column + 1), isBackwards: false) is { } found)
        {
            MoveTo(found.Row, found.Column);
            return true;
        }

        return false;
    }

    /// <summary>Selects the next or the previous place with a text.</summary>
    public bool SelectNext(string text, bool isBackwards = false)
    {
        if (Find(text, isBackwards ? SelectionStart : SelectionEnd, isBackwards) is not { } found)
        {
            return false;
        }

        MoveTo(found.Row, found.Column);
        MoveTo(found.Row, found.Column + text.Length, isSelecting: true);
        return true;
    }

    /// <summary>Replaces every place with a text at once, as one change.</summary>
    /// <returns>How many there were.</returns>
    public int ReplaceAll(string text, string replacement)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        int count = _lines.Sum(line => CountOf(line, text));
        if (count > 0)
        {
            string changed = Text.Replace(text, replacement, StringComparison.OrdinalIgnoreCase);
            TextPosition cursor = Cursor;
            Replace(default, new TextPosition(_lines.Count - 1, _lines[^1].Length), changed);
            MoveTo(cursor.Row, cursor.Column);
        }

        return count;
    }

    public string GetText(TextPosition start, TextPosition end)
    {
        if (start.Row == end.Row)
        {
            return _lines[start.Row][start.Column..end.Column];
        }

        return string.Join('\n',
        [
            _lines[start.Row][start.Column..], .. _lines[(start.Row + 1)..end.Row], _lines[end.Row][..end.Column],
        ]);
    }

    private static string[] SplitLines(string text) => text.ReplaceLineEndings("\n").Split('\n');

    private static TextPosition EndOf(TextPosition start, string text)
    {
        int lines = text.Count(character => character == '\n');
        return lines == 0
            ? start with { Column = start.Column + text.Length }
            : new TextPosition(start.Row + lines, text.Length - text.LastIndexOf('\n') - 1);
    }

    private static bool IsWordCharacter(char character) => char.IsLetterOrDigit(character) || character == '_';

    private static int CountOf(string line, string text)
    {
        int count = 0;
        for (int i = line.IndexOf(text, StringComparison.OrdinalIgnoreCase); i >= 0; i = line.IndexOf(text, i + text.Length, StringComparison.OrdinalIgnoreCase))
        {
            count++;
        }

        return count;
    }

    private void SetCursor(TextPosition position, bool isSelecting)
    {
        Cursor = position;
        if (!isSelecting)
        {
            Anchor = position;
        }
    }

    /// <summary>Every change of the text goes through here.</summary>
    private void Replace(TextPosition start, TextPosition end, string text)
    {
        text = text.ReplaceLineEndings("\n");
        string removed = GetText(start, end);
        if (removed.Length == 0 && text.Length == 0)
        {
            return;
        }

        TextPosition before = Cursor;
        Exchange(start, end, text);
        Remember(new Edit(start, removed, text, before));
        SetCursor(EndOf(start, text), isSelecting: false);
    }

    private void Exchange(TextPosition start, TextPosition end, string text)
    {
        string[] parts = text.Split('\n');
        string tail = _lines[end.Row][end.Column..];
        parts[0] = _lines[start.Row][..start.Column] + parts[0];
        parts[^1] += tail;
        if (parts.Length == 1 && start.Row == end.Row)
        {
            _lines[start.Row] = parts[0];
        }
        else
        {
            _lines.RemoveRange(start.Row, end.Row - start.Row + 1);
            _lines.InsertRange(start.Row, parts);
        }

        Changed?.Invoke(start.Row);
    }

    /// <summary>Letters typed one after the other are undone together, word by word.</summary>
    private void Remember(Edit edit)
    {
        _redo.Clear();
        bool isLetter = edit is { Removed: "", Inserted: [var typed] } && typed != '\n';
        if (isLetter && _canJoin && _undo is [.., var last] && EndOf(last.Start, last.Inserted) == edit.Start
            && !(char.IsWhiteSpace(edit.Inserted[0]) && !char.IsWhiteSpace(last.Inserted[^1])))
        {
            _undo[^1] = last with { Inserted = last.Inserted + edit.Inserted };
        }
        else
        {
            _undo.Add(edit);
        }

        _canJoin = isLetter;
        if (_undo.Count > MaximumEdits)
        {
            _isSavedStateLost |= _saved is null || _saved == _undo[0];
            _undo.RemoveAt(0);
        }
    }

    private TextPosition Before(TextPosition place) =>
        place.Column > 0 ? place with { Column = place.Column - 1 }
        : place.Row > 0 ? new TextPosition(place.Row - 1, _lines[place.Row - 1].Length)
        : place;

    private TextPosition After(TextPosition place) =>
        place.Column < _lines[place.Row].Length ? place with { Column = place.Column + 1 }
        : place.Row < _lines.Count - 1 ? new TextPosition(place.Row + 1, 0)
        : place;

    private TextPosition FindWordStart(TextPosition place)
    {
        if (place.Column == 0)
        {
            return Before(place);
        }

        string line = _lines[place.Row];
        int i = place.Column;
        while (i > 0 && !IsWordCharacter(line[i - 1]))
        {
            i--;
        }

        while (i > 0 && IsWordCharacter(line[i - 1]))
        {
            i--;
        }

        return place with { Column = i };
    }

    private TextPosition FindWordEnd(TextPosition place)
    {
        string line = _lines[place.Row];
        if (place.Column == line.Length)
        {
            return After(place);
        }

        int i = place.Column;
        while (i < line.Length && IsWordCharacter(line[i]))
        {
            i++;
        }

        while (i < line.Length && !IsWordCharacter(line[i]))
        {
            i++;
        }

        return place with { Column = i };
    }

    private TextPosition? Find(string text, TextPosition from, bool isBackwards)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        // The line of the start comes twice: first the part behind the start, at the end the part before it.
        for (int i = 0; i <= _lines.Count; i++)
        {
            int row = ((from.Row + (isBackwards ? -i : i)) % _lines.Count + _lines.Count) % _lines.Count;
            string line = _lines[row];
            int found = isBackwards
                ? line.AsSpan(0, i == 0 ? Math.Min(from.Column, line.Length) : line.Length).LastIndexOf(text, StringComparison.OrdinalIgnoreCase)
                : line.IndexOf(text, i == 0 ? Math.Min(from.Column, line.Length) : 0, StringComparison.OrdinalIgnoreCase);
            if (found >= 0)
            {
                return new TextPosition(row, found);
            }
        }

        return null;
    }

    private sealed record Edit(TextPosition Start, string Removed, string Inserted, TextPosition CursorBefore);
}
