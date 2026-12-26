using System.Text;
using TheSailOS.Core.Shell.Editing;

namespace TheSailOS.Core.Consoles;

/// <summary>
/// The screen of a terminal in a window. The shell writes and waits for keys on its thread, the window draws and
/// passes the keys on from its own. Lines that leave the screen at the top are kept for a while.
/// </summary>
public sealed class TerminalScreen : ILineScreen
{
    public const int MinimumWidth = 20;
    public const int MinimumHeight = 4;
    private const int MaximumHistory = 1000;

    /// <summary>The history is cut in larger pieces, because each time all lines move.</summary>
    private const int HistoryReserve = 200;
    private const int TabWidth = 8;

    private readonly object _lock = new();
    private readonly List<TerminalCell[]> _lines = [];
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private int _left;
    private int _top;
    private bool _isClosed;

    public TerminalScreen(int width, int height)
    {
        Width = Math.Max(width, MinimumWidth);
        Height = Math.Max(height, MinimumHeight);
        for (int i = 0; i < Height; i++)
        {
            _lines.Add(NewLine());
        }
    }

    /// <summary>Raised on the thread that has changed something.</summary>
    public event Action? Changed;

    public int Width { get; private set; }

    public int Height { get; private set; }

    public int CursorLeft
    {
        get
        {
            lock (_lock)
            {
                return _left;
            }
        }
    }

    public int CursorTop
    {
        get
        {
            lock (_lock)
            {
                return _top;
            }
        }
    }

    public bool IsCursorVisible { get; private set; } = true;

    /// <summary>All lines, those above the screen first.</summary>
    public int LineCount
    {
        get
        {
            lock (_lock)
            {
                return _lines.Count;
            }
        }
    }

    /// <summary>How many lines are above the screen.</summary>
    public int HistoryCount => LineCount - Height;

    /// <exception cref="OperationCanceledException">The window was closed.</exception>
    public ConsoleKeyInfo ReadKey()
    {
        lock (_lock)
        {
            while (_keys.Count == 0)
            {
                ThrowIfClosed();
                Monitor.Wait(_lock);
            }

            return _keys.Dequeue();
        }
    }

    /// <exception cref="OperationCanceledException">The window was closed.</exception>
    public bool WaitForKey(TimeSpan timeout)
    {
        long end = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
        lock (_lock)
        {
            while (_keys.Count == 0)
            {
                ThrowIfClosed();
                long remaining = end - Environment.TickCount64;
                if (remaining <= 0 || !Monitor.Wait(_lock, (int)remaining))
                {
                    return _keys.Count > 0;
                }
            }

            return true;
        }
    }

    /// <summary>Somebody has pressed a key in the window.</summary>
    public void Press(ConsoleKeyInfo key)
    {
        lock (_lock)
        {
            _keys.Enqueue(key);
            Monitor.PulseAll(_lock);
        }
    }

    /// <summary>Whether Ctrl+C was pressed since the last call. It also discards what was typed before it.</summary>
    public bool TakeInterrupt()
    {
        lock (_lock)
        {
            if (_isClosed)
            {
                return true;
            }

            if (!_keys.Any(IsInterrupt))
            {
                return false;
            }

            while (!IsInterrupt(_keys.Dequeue()))
            {
            }

            return true;
        }

        static bool IsInterrupt(ConsoleKeyInfo key) => key is { Key: ConsoleKey.C, Modifiers: ConsoleModifiers.Control };
    }

    /// <summary>Wakes whoever waits for a key; nobody will press one any more.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
            Monitor.PulseAll(_lock);
        }
    }

    public void Write(string text) => Write(text, ConsoleColor.White);

    public void Write(string text, ConsoleColor color)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_lock)
        {
            foreach (char character in text)
            {
                Write(character, color);
            }
        }

        Changed?.Invoke();
    }

    public void SetCursor(int left, int top)
    {
        lock (_lock)
        {
            // The window may have become smaller since the caller asked for its size.
            _left = Math.Clamp(left, 0, Width - 1);
            _top = Math.Clamp(top, 0, Height - 1);
        }

        Changed?.Invoke();
    }

    public void SetCursorVisible(bool isVisible)
    {
        IsCursorVisible = isVisible;
        Changed?.Invoke();
    }

    /// <summary>Clears the screen and the lines above it.</summary>
    public void Clear()
    {
        lock (_lock)
        {
            _lines.Clear();
            for (int i = 0; i < Height; i++)
            {
                _lines.Add(NewLine());
            }

            (_left, _top) = (0, 0);
        }

        Changed?.Invoke();
    }

    /// <summary>The window has another size. The line of the cursor stays on the screen.</summary>
    public void Resize(int width, int height)
    {
        width = Math.Max(width, MinimumWidth);
        height = Math.Max(height, MinimumHeight);
        lock (_lock)
        {
            if (width == Width && height == Height)
            {
                return;
            }

            if (width != Width)
            {
                Width = width;
                for (int i = 0; i < _lines.Count; i++)
                {
                    TerminalCell[] line = NewLine();
                    Array.Copy(_lines[i], line, Math.Min(line.Length, _lines[i].Length));
                    _lines[i] = line;
                }
            }

            int cursor = _lines.Count - Height + _top;

            // Empty lines below the cursor go first, then lines leave at the top.
            while (_lines.Count > height && _lines.Count - 1 > cursor && _lines[^1].All(static cell => cell.Character == ' '))
            {
                _lines.RemoveAt(_lines.Count - 1);
            }

            while (_lines.Count < height)
            {
                _lines.Add(NewLine());
            }

            Height = height;
            _top = Math.Clamp(cursor - (_lines.Count - height), 0, height - 1);
            _left = Math.Min(_left, width - 1);
        }

        Changed?.Invoke();
    }

    /// <summary>Copies a line for drawing. What the line does not have stays empty.</summary>
    /// <param name="index">From the oldest line on.</param>
    /// <param name="cells">Where it goes.</param>
    public void CopyLine(int index, Span<TerminalCell> cells)
    {
        cells.Fill(new TerminalCell(' ', ConsoleColor.Gray));
        lock (_lock)
        {
            if (index >= 0 && index < _lines.Count)
            {
                ReadOnlySpan<TerminalCell> line = _lines[index];
                line[..Math.Min(line.Length, cells.Length)].CopyTo(cells);
            }
        }
    }

    /// <summary>The text between two places, for the clipboard. Lines lose the spaces at their end.</summary>
    public string GetText((int Line, int Column) start, (int Line, int Column) end)
    {
        var text = new StringBuilder();
        lock (_lock)
        {
            for (int i = Math.Max(0, start.Line); i <= end.Line && i < _lines.Count; i++)
            {
                TerminalCell[] line = _lines[i];
                int from = i == start.Line ? Math.Min(start.Column, line.Length) : 0;
                int to = i == end.Line ? Math.Min(end.Column, line.Length) : line.Length;
                string part = string.Concat(line[from..Math.Max(from, to)].Select(cell => cell.Character)).TrimEnd();
                text.Append(i > start.Line ? "\n" : "").Append(part);
            }
        }

        return text.ToString();
    }

    private void Write(char character, ConsoleColor color)
    {
        switch (character)
        {
            case '\n':
                NextLine();
                break;
            case '\r':
                _left = 0;
                break;
            case '\b':
                _left = Math.Max(0, _left - 1);
                break;
            case '\t':
                do
                {
                    Write(' ', color);
                }
                while (_left % TabWidth != 0);
                break;
            default:
                _lines[_lines.Count - Height + _top][_left++] = new TerminalCell(character, color);
                if (_left == Width)
                {
                    NextLine();
                }

                break;
        }
    }

    private void NextLine()
    {
        _left = 0;
        if (_top < Height - 1)
        {
            _top++;
            return;
        }

        _lines.Add(NewLine());
        if (_lines.Count > Height + MaximumHistory + HistoryReserve)
        {
            _lines.RemoveRange(0, HistoryReserve);
        }
    }

    private TerminalCell[] NewLine()
    {
        var line = new TerminalCell[Width];
        Array.Fill(line, new TerminalCell(' ', ConsoleColor.Gray));
        return line;
    }

    private void ThrowIfClosed()
    {
        if (_isClosed)
        {
            throw new OperationCanceledException();
        }
    }
}
