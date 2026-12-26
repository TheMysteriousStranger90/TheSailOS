using System.Text;

namespace TheSailOS.Core.Shell.Editing;

/// <summary>
/// Reads one line: arrows, Home, End and Ctrl+arrows move, Up and Down go through the history, Tab completes.
/// With something typed, Up finds only the commands that start with it.
/// </summary>
public sealed class LineEditor(ILineScreen screen)
{
    private const int MaximumLength = 4096;
    private const int MaximumCandidates = 100;

    private static readonly TimeSpan s_messageInterval = TimeSpan.FromMilliseconds(200);

    private readonly StringBuilder _line = new();
    private int _cursor;

    /// <summary>The screen row where the line starts. It becomes smaller when the screen scrolls.</summary>
    private int _top;
    private int _left;
    private int _drawnLength;

    /// <param name="writePrompt">Writes what stands before the line. It is written again after a list of completions.</param>
    /// <param name="history">Earlier commands, oldest first.</param>
    /// <param name="complete">Finds completions for a line and a cursor position.</param>
    /// <param name="takeMessage">Returns text that has to be shown now, above the line, or <see langword="null"/>.</param>
    /// <returns>The line, or <see langword="null"/> after Ctrl+C.</returns>
    public string? ReadLine(
        Action writePrompt,
        IReadOnlyList<string> history,
        Func<string, int, Completion?>? complete = null,
        Func<string?>? takeMessage = null)
    {
        ArgumentNullException.ThrowIfNull(writePrompt);
        ArgumentNullException.ThrowIfNull(history);

        _line.Clear();
        _cursor = 0;
        Begin(writePrompt);

        int historyIndex = history.Count;
        string typed = "";
        bool isListWanted = false;
        while (true)
        {
            while (takeMessage is not null && !screen.WaitForKey(s_messageInterval))
            {
                if (takeMessage() is { } message)
                {
                    ShowAbove(message, writePrompt);
                }
            }

            ConsoleKeyInfo key = screen.ReadKey();

            // The window of a terminal may have got another height meanwhile.
            _top = screen.CursorTop - ((_left + _cursor) / screen.Width);
            bool isControl = key.Modifiers.HasFlag(ConsoleModifiers.Control) && !key.Modifiers.HasFlag(ConsoleModifiers.Alt);
            bool isTab = key.Key == ConsoleKey.Tab;

            switch (key.Key)
            {
                case ConsoleKey.Enter:
                    MoveTo(_line.Length);
                    screen.Write("\n");
                    return _line.ToString();

                case ConsoleKey.C when isControl:
                    MoveTo(_line.Length);
                    screen.Write("^C\n");
                    return null;

                case ConsoleKey.L when isControl:
                    screen.Clear();
                    Begin(writePrompt);
                    Draw(_cursor);
                    break;

                case ConsoleKey.U when isControl:
                    Replace(0, _cursor, "");
                    break;

                case ConsoleKey.K when isControl:
                    Replace(_cursor, _line.Length, "");
                    break;

                case ConsoleKey.W when isControl:
                    Replace(FindWordStart(), _cursor, "");
                    break;

                case ConsoleKey.A when isControl:
                case ConsoleKey.Home:
                    MoveTo(0);
                    break;

                case ConsoleKey.E when isControl:
                case ConsoleKey.End:
                    MoveTo(_line.Length);
                    break;

                case ConsoleKey.LeftArrow:
                    MoveTo(isControl ? FindWordStart() : Math.Max(0, _cursor - 1));
                    break;

                case ConsoleKey.RightArrow:
                    MoveTo(isControl ? FindWordEnd() : Math.Min(_line.Length, _cursor + 1));
                    break;

                case ConsoleKey.Backspace when _cursor > 0:
                    Replace(_cursor - 1, _cursor, "");
                    break;

                case ConsoleKey.Delete when _cursor < _line.Length:
                    Replace(_cursor, _cursor + 1, "");
                    break;

                case ConsoleKey.UpArrow:
                case ConsoleKey.DownArrow:
                    if (historyIndex == history.Count)
                    {
                        typed = _line.ToString();
                    }

                    int found = FindInHistory(history, historyIndex, typed, key.Key == ConsoleKey.UpArrow ? -1 : 1);
                    if (found != historyIndex)
                    {
                        historyIndex = found;
                        Replace(0, _line.Length, found == history.Count ? typed : history[found]);
                    }

                    continue;

                case ConsoleKey.Tab:
                    if (complete?.Invoke(_line.ToString(), _cursor) is { } completion)
                    {
                        Complete(completion, isListWanted, writePrompt);
                    }

                    break;

                default:
                    if (!isControl && !char.IsControl(key.KeyChar) && _line.Length < MaximumLength)
                    {
                        Insert(key.KeyChar);
                    }

                    break;
            }

            // After any change the search starts again from the newest command.
            historyIndex = history.Count;
            isListWanted = isTab;
        }
    }

    private static int FindInHistory(IReadOnlyList<string> history, int from, string start, int step)
    {
        for (int i = from + step; i >= 0 && i < history.Count; i += step)
        {
            if (history[i].StartsWith(start, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return step > 0 ? history.Count : from;
    }

    private void Begin(Action writePrompt)
    {
        writePrompt();
        _left = screen.CursorLeft;
        _top = screen.CursorTop;
        _drawnLength = 0;
    }

    /// <summary>Writes a message where the line is, and the line again below it.</summary>
    private void ShowAbove(string message, Action writePrompt)
    {
        int cursor = _cursor;
        screen.SetCursor(0, _top);
        screen.Write(new string(' ', _left + _drawnLength));
        FollowScrolling(_drawnLength);
        screen.SetCursor(0, _top);
        screen.Write(message.TrimEnd('\n') + "\n", ConsoleColor.Cyan);
        Begin(writePrompt);
        Draw(cursor);
    }

    private void Insert(char character)
    {
        if (_cursor < _line.Length)
        {
            Replace(_cursor, _cursor, character.ToString());
            return;
        }

        // The usual case: nothing else on the screen changes.
        _line.Append(character);
        _cursor++;
        _drawnLength = _line.Length;
        screen.Write(character.ToString());
        FollowScrolling(_line.Length);
    }

    private void Replace(int start, int end, string text)
    {
        _line.Remove(start, end - start).Insert(start, text);
        Draw(start + text.Length);
    }

    /// <summary>Writes the whole line again and covers what was longer before.</summary>
    private void Draw(int cursor)
    {
        screen.SetCursor(_left, _top);
        int length = Math.Max(_line.Length, _drawnLength);
        screen.Write(_line.ToString().PadRight(length));
        FollowScrolling(length);
        _drawnLength = _line.Length;
        MoveTo(cursor);
    }

    private void MoveTo(int cursor)
    {
        _cursor = cursor;
        int cell = _left + cursor;
        screen.SetCursor(cell % screen.Width, _top + (cell / screen.Width));
    }

    /// <summary>When the end of the text is higher than expected, the screen has scrolled by the difference.</summary>
    private void FollowScrolling(int writtenLength) =>
        _top = screen.CursorTop - ((_left + writtenLength) / screen.Width);

    private int FindWordStart()
    {
        int i = _cursor;
        while (i > 0 && char.IsWhiteSpace(_line[i - 1]))
        {
            i--;
        }

        while (i > 0 && !char.IsWhiteSpace(_line[i - 1]))
        {
            i--;
        }

        return i;
    }

    private int FindWordEnd()
    {
        int i = _cursor;
        while (i < _line.Length && char.IsWhiteSpace(_line[i]))
        {
            i++;
        }

        while (i < _line.Length && !char.IsWhiteSpace(_line[i]))
        {
            i++;
        }

        return i;
    }

    private void Complete(Completion completion, bool isListWanted, Action writePrompt)
    {
        IReadOnlyList<CompletionCandidate> candidates = completion.Candidates;
        if (candidates.Count == 0)
        {
            return;
        }

        if (candidates is [var only])
        {
            Replace(completion.Start, _cursor, only.Text + (only.IsFinal ? " " : ""));
            return;
        }

        string common = candidates[0].Text;
        foreach (CompletionCandidate candidate in candidates)
        {
            int length = 0;
            while (length < common.Length && length < candidate.Text.Length
                && char.ToUpperInvariant(common[length]) == char.ToUpperInvariant(candidate.Text[length]))
            {
                length++;
            }

            common = common[..length];
        }

        if (common.Length > _cursor - completion.Start)
        {
            Replace(completion.Start, _cursor, common);
        }
        else if (isListWanted)
        {
            List(candidates, writePrompt);
        }
    }

    /// <summary>Shows the candidates below the line in columns, and the line again below them.</summary>
    private void List(IReadOnlyList<CompletionCandidate> candidates, Action writePrompt)
    {
        int cursor = _cursor;
        MoveTo(_line.Length);
        screen.Write("\n");

        string[] labels = [.. candidates.Take(MaximumCandidates).Select(candidate => candidate.Label)];
        int width = labels.Max(label => label.Length) + 2;
        int columns = Math.Max(1, (screen.Width - 1) / width);
        foreach (string[] row in labels.Chunk(columns))
        {
            screen.Write(string.Concat(row.Select(label => label.PadRight(width))).TrimEnd() + "\n");
        }

        if (candidates.Count > labels.Length)
        {
            screen.Write($"and {candidates.Count - labels.Length} more\n");
        }

        Begin(writePrompt);
        Draw(cursor);
    }
}
