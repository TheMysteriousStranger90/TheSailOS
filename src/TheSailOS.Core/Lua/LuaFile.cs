using System.Text;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Lua;

/// <summary>A file a script has open. All of it is in memory; what was changed is written when it is closed, or with <c>flush</c>.</summary>
internal sealed class LuaFile
{
    private readonly Func<string?>? _readLine;
    private readonly Action<string>? _write;
    private readonly Action<byte[]>? _save;
    private readonly StringBuilder _contents = new();
    private readonly bool _canRead;
    private readonly bool _isAppending;
    private bool _isChanged;
    private int _place;

    /// <summary>A file.</summary>
    /// <param name="path">Where it is.</param>
    /// <param name="contents">What is in it, one character for each byte.</param>
    /// <param name="canRead">Whether the script has opened it for reading.</param>
    /// <param name="isAppending">Whether everything is written at the end.</param>
    /// <param name="save">Writes it, or <see langword="null"/> if it is only read.</param>
    public LuaFile(SailPath path, string contents, bool canRead, bool isAppending, Action<byte[]>? save)
    {
        Path = path;
        _contents.Append(contents);
        _canRead = canRead;
        _isAppending = isAppending;
        _save = save;
    }

    /// <summary>The keyboard or a pipe, or the screen.</summary>
    public LuaFile(Func<string?>? readLine, Action<string>? write)
    {
        _readLine = readLine;
        _write = write;
        _canRead = readLine is not null;
    }

    public SailPath? Path { get; }

    public bool IsClosed { get; private set; }

    public void MarkChanged() => _isChanged = true;

    /// <summary>Reads up to the next line break.</summary>
    /// <param name="keepsBreak">Whether the line break belongs to it.</param>
    /// <returns><see langword="null"/> at the end.</returns>
    public string? ReadLine(bool keepsBreak)
    {
        RequireReadable();
        Fill(static contents => contents.Contains('\n'));
        if (_place >= _contents.Length)
        {
            return null;
        }

        int start = _place;
        while (_place < _contents.Length && _contents[_place] != '\n')
        {
            _place++;
        }

        bool hasBreak = _place < _contents.Length;
        string line = _contents.ToString(start, _place - start + (hasBreak && keepsBreak ? 1 : 0));
        _place += hasBreak ? 1 : 0;
        return line;
    }

    public string ReadAll()
    {
        RequireReadable();
        Fill(static _ => false);
        string rest = _contents.ToString(_place, _contents.Length - _place);
        _place = _contents.Length;
        return rest;
    }

    /// <returns><see langword="null"/> at the end.</returns>
    public string? Read(int count)
    {
        RequireReadable();
        Fill(contents => contents.Length >= count);
        if (_place >= _contents.Length)
        {
            return null;
        }

        string piece = _contents.ToString(_place, Math.Min(count, _contents.Length - _place));
        _place += piece.Length;
        return piece;
    }

    /// <summary>Reads what looks like a number, behind spaces.</summary>
    public string ReadNumber()
    {
        RequireReadable();
        Fill(static contents => contents.Any(char.IsAsciiDigit) && contents.Contains('\n'));
        while (_place < _contents.Length && char.IsWhiteSpace(_contents[_place]))
        {
            _place++;
        }

        const int MaximumLength = 200;
        int start = _place;
        while (_place < _contents.Length && _place - start < MaximumLength && (char.IsAsciiLetterOrDigit(_contents[_place]) || _contents[_place] is '+' or '-' or '.'))
        {
            _place++;
        }

        return _contents.ToString(start, _place - start);
    }

    public void Write(string text, int maximumLength)
    {
        RequireOpen();
        if (_write is not null)
        {
            _write(text);
            return;
        }

        if (_save is null)
        {
            throw new IOException("The file is not open for writing.");
        }

        if (_isAppending)
        {
            _place = _contents.Length;
        }

        if (_place + text.Length > maximumLength)
        {
            throw new IOException("The file gets too long for a script.");
        }

        int covered = Math.Min(text.Length, _contents.Length - _place);
        _contents.Remove(_place, covered).Insert(_place, text);
        _place += text.Length;
        _isChanged = true;
    }

    /// <param name="origin">Such as <c>set</c>, <c>cur</c> or <c>end</c>.</param>
    /// <param name="offset">How far from there.</param>
    /// <returns>The new place.</returns>
    public long Seek(string origin, long offset)
    {
        RequireOpen();
        long target = offset + origin switch
        {
            "set" => 0,
            "cur" => _place,
            "end" => _contents.Length,
            _ => throw new LuaFailedException($"invalid option '{origin}'"),
        };
        if (Path is null || target < 0 || target > _contents.Length)
        {
            throw new IOException("There is no such place in the file.");
        }

        return _place = (int)target;
    }

    public void Flush()
    {
        RequireOpen();
        if (_isChanged && _save is not null)
        {
            _save(LuaState.GetBytes(_contents.ToString()));
            _isChanged = false;
        }
    }

    public void Close()
    {
        if (!IsClosed)
        {
            Flush();
            IsClosed = true;
            _contents.Clear();
        }
    }

    private void RequireOpen()
    {
        if (IsClosed)
        {
            throw new LuaFailedException("attempt to use a closed file");
        }
    }

    private void RequireReadable()
    {
        RequireOpen();
        if (!_canRead)
        {
            throw new IOException("The file is not open for reading.");
        }
    }

    /// <summary>Asks the keyboard or the pipe for more, until there is enough.</summary>
    private void Fill(Func<string, bool> isEnough)
    {
        while (_readLine is not null && !isEnough(_contents.ToString(_place, _contents.Length - _place)))
        {
            if (_readLine() is not { } line)
            {
                return;
            }

            _contents.Remove(0, _place).Append(line).Append('\n');
            _place = 0;
        }
    }
}
