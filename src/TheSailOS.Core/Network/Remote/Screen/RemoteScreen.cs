namespace TheSailOS.Core.Network.Remote.Screen;

/// <summary>
/// Lies between the desktop, which draws on its own thread, and the server that sends the picture to a browser. The
/// desktop never waits for the network: it copies what has changed and goes on. One browser at a time can watch, and only
/// that of the user who works at the machine.
/// </summary>
public sealed class RemoteScreen
{
    /// <summary>Changes are noted in tiles of this size.</summary>
    private const int TileWidth = 64;
    private const int TileHeight = 16;

    /// <summary>More pixels in one area would need a larger buffer.</summary>
    internal const int LargestArea = 64 * 1024;
    private const int MaximumInputs = 1000;
    private const int MaximumText = 256 * 1024;

    private readonly Lock _lock = new();
    private readonly List<ScreenInput> _input = [];
    private int[] _picture = [];
    private bool[] _changed = [];
    private int _columns;
    private int _rows;
    private bool _isOpen;
    private volatile bool _wantsAll;
    private string _cursor = "default";
    private string? _owner;
    private volatile ScreenViewer? _viewer;

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>Whether a browser shows the desktop.</summary>
    public bool IsWatched => _viewer is not null;

    /// <summary>The desktop has started, or has another size now. Whoever watches goes on and gets everything again.</summary>
    public void Open(int width, int height)
    {
        lock (_lock)
        {
            if (_viewer is not null && (width, height) != (Width, Height))
            {
                _picture = new int[width * height];
                _wantsAll = true;
            }

            (Width, Height) = (width, height);
            (_columns, _rows) = ((width + TileWidth - 1) / TileWidth, (height + TileHeight - 1) / TileHeight);
            _changed = new bool[_columns * _rows];
            _isOpen = true;
        }
    }

    /// <summary>The desktop has ended.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isOpen = false;
            EndViewer(ScreenEnd.NoDesktop);
        }
    }

    /// <summary>
    /// Tells whose desktop will be seen from now on, before it is drawn. Whoever watches and is somebody else is out.
    /// </summary>
    /// <param name="userName">The user, or <see langword="null"/> for the login.</param>
    public void SetOwner(string? userName)
    {
        lock (_lock)
        {
            _owner = userName;
            if (_viewer is { } viewer && !IsFor(viewer.UserName))
            {
                EndViewer(ScreenEnd.OtherUser);
            }
        }
    }

    /// <summary>Whether <see cref="Present"/> has to be called with the whole picture, because a browser has just come.</summary>
    public bool TakeWantsAll()
    {
        if (!_wantsAll)
        {
            return false;
        }

        _wantsAll = false;
        return true;
    }

    /// <summary>Takes over a part of a finished frame. Without a browser it does nothing.</summary>
    /// <param name="pixels">The whole frame.</param>
    /// <param name="area">What has changed.</param>
    public void Present(ReadOnlySpan<int> pixels, ScreenArea area)
    {
        if (!IsWatched)
        {
            return;
        }

        int right = Math.Min(area.X + area.Width, Width), bottom = Math.Min(area.Y + area.Height, Height);
        int left = Math.Max(area.X, 0), top = Math.Max(area.Y, 0);
        if (left >= right || top >= bottom)
        {
            return;
        }

        for (int y = top; y < bottom; y++)
        {
            pixels.Slice((y * Width) + left, right - left).CopyTo(_picture.AsSpan((y * Width) + left));
        }

        // Only now: whoever finds the mark must find the pixels too.
        lock (_lock)
        {
            for (int row = top / TileHeight; row <= (bottom - 1) / TileHeight; row++)
            {
                _changed.AsSpan((row * _columns) + (left / TileWidth), ((right - 1) / TileWidth) - (left / TileWidth) + 1).Fill(true);
            }
        }
    }

    /// <param name="cursor">What the mouse looks like, as CSS calls it.</param>
    public void SetCursor(string cursor)
    {
        lock (_lock)
        {
            _cursor = cursor;
            _viewer?.Cursor = cursor;
        }
    }

    /// <summary>Something was copied on the desktop.</summary>
    public void SetClipboard(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        lock (_lock)
        {
            if (text.Length <= MaximumText)
            {
                _viewer?.Clipboard = text;
            }
        }
    }

    /// <summary>What was done in the browser since the last call.</summary>
    public IReadOnlyList<ScreenInput> TakeInput()
    {
        if (!IsWatched)
        {
            return [];
        }

        lock (_lock)
        {
            if (_input.Count == 0)
            {
                return [];
            }

            ScreenInput[] input = [.. _input];
            _input.Clear();
            return input;
        }
    }

    /// <summary>Somebody wants to watch. An older browser of the same user is out.</summary>
    internal (ScreenViewer? Viewer, ScreenEnd Problem) Connect(string userName)
    {
        lock (_lock)
        {
            if (!_isOpen)
            {
                return (null, ScreenEnd.NoDesktop);
            }

            if (!IsFor(userName) || (_viewer is { } other && !other.UserName.Equals(userName, StringComparison.OrdinalIgnoreCase)))
            {
                return (null, ScreenEnd.OtherUser);
            }

            EndViewer(ScreenEnd.Replaced);
            if (_picture.Length != Width * Height)
            {
                // Kept afterwards: the kernel may not have so much memory in one piece later.
                _picture = new int[Width * Height];
            }

            Array.Clear(_changed);
            _viewer = new ScreenViewer(this, userName) { Cursor = _cursor };
            _wantsAll = true;
            return (_viewer, ScreenEnd.None);
        }
    }

    internal void End(ScreenViewer viewer, ScreenEnd reason)
    {
        lock (_lock)
        {
            if (_viewer == viewer)
            {
                EndViewer(reason);
            }
        }
    }

    internal void AddInput(ScreenViewer viewer, ScreenInput input)
    {
        lock (_lock)
        {
            if (_viewer != viewer)
            {
                return;
            }

            // Of several movements in a row only the last one matters.
            if (input.Kind == ScreenInputKind.Mouse && _input is [.., { Kind: ScreenInputKind.Mouse } last] && last.Buttons == input.Buttons)
            {
                _input[^1] = input;
            }
            else if (_input.Count < MaximumInputs)
            {
                _input.Add(input);
            }
        }
    }

    /// <summary>What has changed since the last call, in areas that do not overlap.</summary>
    /// <param name="viewer">Who asks.</param>
    /// <param name="size">The size the viewer knows. With another one there is nothing for it.</param>
    /// <param name="areas">Gets the areas.</param>
    /// <returns>All pixels, as 0xFFRRGGBB. They change while somebody reads them; the change is reported afterwards.</returns>
    internal ReadOnlySpan<int> TakeChanges(ScreenViewer viewer, (int Width, int Height) size, List<ScreenArea> areas)
    {
        areas.Clear();
        lock (_lock)
        {
            if (_viewer != viewer || size != (Width, Height))
            {
                return [];
            }

            for (int row = 0; row < _rows; row++)
            {
                Span<bool> tiles = _changed.AsSpan(row * _columns, _columns);
                for (int start = tiles.IndexOf(true); start >= 0; start = tiles.IndexOf(true))
                {
                    int count = tiles[start..].IndexOf(false);
                    count = count < 0 ? _columns - start : count;
                    tiles.Slice(start, count).Clear();
                    Add(areas, start * TileWidth, row * TileHeight, count * TileWidth);
                }
            }

            return _picture;
        }
    }

    internal (string? Cursor, string? Clipboard) TakeNews(ScreenViewer viewer)
    {
        lock (_lock)
        {
            (string? Cursor, string? Clipboard) news = (viewer.Cursor, viewer.Clipboard);
            (viewer.Cursor, viewer.Clipboard) = (null, null);
            return news;
        }
    }

    /// <summary>Areas of the same width below each other become one, because rows are packed by the row above.</summary>
    private void Add(List<ScreenArea> areas, int x, int y, int width)
    {
        width = Math.Min(width, Width - x);
        int height = Math.Min(TileHeight, Height - y);
        for (int i = areas.Count - 1; i >= 0 && areas[i].Y + areas[i].Height >= y; i--)
        {
            ScreenArea above = areas[i];
            if (above.X == x && above.Width == width && above.Y + above.Height == y && width * (above.Height + height) <= LargestArea)
            {
                areas[i] = above with { Height = above.Height + height };
                return;
            }
        }

        areas.Add(new ScreenArea(x, y, width, height));
    }

    private bool IsFor(string userName) => _owner is null || _owner.Equals(userName, StringComparison.OrdinalIgnoreCase);

    private void EndViewer(ScreenEnd reason)
    {
        _viewer?.SetEnd(reason);
        _viewer = null;
        _wantsAll = false;

        // What was typed for one user must not reach the next one.
        _input.Clear();
    }
}
