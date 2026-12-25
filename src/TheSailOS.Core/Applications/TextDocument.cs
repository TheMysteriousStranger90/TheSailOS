namespace TheSailOS.Core.Applications;

/// <summary>A text being edited: lines, a cursor and whether something has changed.</summary>
public sealed class TextDocument
{
    private readonly List<string> _lines;

    public TextDocument(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        _lines = [.. text.ReplaceLineEndings("\n").Split('\n')];
    }

    public IReadOnlyList<string> Lines => _lines;

    public int Row { get; private set; }

    public int Column { get; private set; }

    public bool IsChanged { get; private set; }

    /// <summary>The whole text with Unix line ends.</summary>
    public string Text => string.Join('\n', _lines);

    public void MarkSaved() => IsChanged = false;

    /// <summary>Moves the cursor, but not out of the text.</summary>
    public void MoveTo(int row, int column)
    {
        Row = Math.Clamp(row, 0, _lines.Count - 1);
        Column = Math.Clamp(column, 0, _lines[Row].Length);
    }

    public void MoveLeft()
    {
        if (Column > 0)
        {
            Column--;
        }
        else if (Row > 0)
        {
            MoveTo(Row - 1, int.MaxValue);
        }
    }

    public void MoveRight()
    {
        if (Column < _lines[Row].Length)
        {
            Column++;
        }
        else if (Row < _lines.Count - 1)
        {
            MoveTo(Row + 1, 0);
        }
    }

    public void Insert(char character)
    {
        _lines[Row] = _lines[Row].Insert(Column, character.ToString());
        Column++;
        IsChanged = true;
    }

    public void InsertLineEnd()
    {
        string line = _lines[Row];
        _lines[Row] = line[..Column];
        _lines.Insert(Row + 1, line[Column..]);
        MoveTo(Row + 1, 0);
        IsChanged = true;
    }

    /// <summary>Removes the character before the cursor, or the line end at the start of a line.</summary>
    public void DeleteBack()
    {
        if (Row == 0 && Column == 0)
        {
            return;
        }

        MoveLeft();
        Delete();
    }

    /// <summary>Removes the character at the cursor, or the line end at the end of a line.</summary>
    public void Delete()
    {
        if (Column < _lines[Row].Length)
        {
            _lines[Row] = _lines[Row].Remove(Column, 1);
        }
        else if (Row < _lines.Count - 1)
        {
            _lines[Row] += _lines[Row + 1];
            _lines.RemoveAt(Row + 1);
        }
        else
        {
            return;
        }

        IsChanged = true;
    }

    public void DeleteLine()
    {
        if (_lines.Count > 1)
        {
            _lines.RemoveAt(Row);
        }
        else
        {
            _lines[0] = "";
        }

        MoveTo(Row, Column);
        IsChanged = true;
    }

    /// <summary>Goes to the next place with a text, from the top again if there is none below.</summary>
    public bool FindNext(string text)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        for (int i = 0; i <= _lines.Count; i++)
        {
            int row = (Row + i) % _lines.Count;
            int from = i == 0 ? Math.Min(Column + 1, _lines[row].Length) : 0;
            int found = _lines[row].IndexOf(text, from, StringComparison.OrdinalIgnoreCase);
            if (found >= 0)
            {
                MoveTo(row, found);
                return true;
            }
        }

        return false;
    }
}
