namespace TheSailOS.Core.Windowing;

/// <summary>
/// The rules for the windows: their order, places and virtual desktops. It draws nothing and knows no controls;
/// the view follows <see cref="Changed"/>. All calls come from the UI thread.
/// </summary>
public sealed class WindowManager
{
    public const int WorkspaceCount = 4;

    /// <summary>The height of a title bar. This much of a window always stays within reach.</summary>
    public const int TitleHeight = 40;

    /// <summary>How close to the edge of the desktop the pointer has to come.</summary>
    private const int SnapDistance = 12;
    private const int ReachableWidth = 120;
    private const int CascadeStep = 32;
    private const int CascadeLength = 8;

    /// <summary>From the lowest window to the one on top.</summary>
    private readonly List<ManagedWindow> _windows = [];
    private WindowBounds _workArea;
    private int _lastId;
    private int _opened;
    private Operation? _operation;

    public WindowManager(WindowBounds workArea)
    {
        _workArea = workArea;
        Screen = workArea;
    }

    /// <summary>Raised after anything here is different.</summary>
    public event EventHandler? Changed;

    /// <summary>The part of the desktop for windows, without bars.</summary>
    public WindowBounds WorkArea
    {
        get => _workArea;
        set
        {
            if (value == _workArea)
            {
                return;
            }

            _workArea = value;
            foreach (ManagedWindow window in _windows)
            {
                window.NormalBounds = MoveInside(FitSize(window.NormalBounds, window));
            }

            OnChanged();
        }
    }

    /// <summary>The whole screen with the place of the bars, for a window that covers them.</summary>
    public WindowBounds Screen
    {
        get;
        set
        {
            if (value != field)
            {
                field = value;
                OnChanged();
            }
        }
    }

    /// <summary>Whether a window that can be seen fills the screen, so that there is no room for the bars. Another one may lie over it.</summary>
    public bool IsFullScreen => _windows.Exists(window =>
        window is { Placement: WindowPlacement.FullScreen, IsMinimized: false } && window.Workspace == CurrentWorkspace);

    /// <summary>All windows from the lowest to the one on top.</summary>
    public IReadOnlyList<ManagedWindow> Windows => _windows;

    /// <summary>The virtual desktop that is shown, from 0.</summary>
    public int CurrentWorkspace { get; private set; }

    /// <summary>The window that gets the keys: the highest visible one.</summary>
    public ManagedWindow? Active => _windows.LastOrDefault(IsVisible);

    /// <summary>What the dragged window will fill when it is let go, or <see langword="null"/>.</summary>
    public WindowBounds? SnapPreview =>
        _operation is { Snap: not WindowPlacement.Normal } operation ? GetArea(operation.Snap) : null;

    public bool IsVisible(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return !window.IsMinimized && window.Workspace == CurrentWorkspace;
    }

    public WindowBounds GetBounds(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return window.Placement == WindowPlacement.Normal ? window.NormalBounds : GetArea(window.Placement);
    }

    /// <summary>Opens a window on the current virtual desktop, a little beside the last one.</summary>
    public ManagedWindow Open(string appId, int width, int height, int minimumWidth = 240, int minimumHeight = 160)
    {
        int step = _opened++ % CascadeLength * CascadeStep;
        width = Math.Min(width, _workArea.Width);
        height = Math.Min(height, _workArea.Height);
        int x = _workArea.X + Math.Min(((_workArea.Width - width) / 4) + step, _workArea.Width - width);
        int y = _workArea.Y + Math.Min(((_workArea.Height - height) / 4) + step, _workArea.Height - height);
        var window = new ManagedWindow(
            ++_lastId, appId, new WindowBounds(x, y, width, height), Math.Min(minimumWidth, width), Math.Min(minimumHeight, height), CurrentWorkspace);
        _windows.Add(window);
        OnChanged();
        return window;
    }

    public void Close(ManagedWindow window)
    {
        EndOperation(window);
        if (_windows.Remove(window))
        {
            OnChanged();
        }
    }

    /// <summary>Brings a window to the front, also from another virtual desktop or if it was minimized.</summary>
    public void Activate(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window == Active)
        {
            return;
        }

        window.IsMinimized = false;
        CurrentWorkspace = window.Workspace;
        MoveInOrder(window, _windows.Count - 1);
        OnChanged();
    }

    public void Minimize(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        EndOperation(window);
        window.IsMinimized = true;

        // Behind all others, so that Alt+Tab offers it last.
        MoveInOrder(window, 0);
        OnChanged();
    }

    public void Place(ManagedWindow window, WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.Placement = placement;
        window.IsMinimized = false;
        OnChanged();
    }

    public void ToggleMaximized(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        Place(window, window.Placement == WindowPlacement.Maximized ? WindowPlacement.Normal : WindowPlacement.Maximized);
    }

    /// <summary>Lets a window fill the whole screen, or puts it back to where it was.</summary>
    public void ToggleFullScreen(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        EndOperation(window);
        if (window.Placement == WindowPlacement.FullScreen)
        {
            Place(window, window.PlacementBefore);
        }
        else
        {
            window.PlacementBefore = window.Placement;
            Place(window, WindowPlacement.FullScreen);
        }
    }

    /// <summary>One step down: from filling a part to a window, from a window to the dock.</summary>
    public void Lower(ManagedWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Placement == WindowPlacement.Normal)
        {
            Minimize(window);
        }
        else if (window.Placement == WindowPlacement.FullScreen)
        {
            ToggleFullScreen(window);
        }
        else
        {
            Place(window, WindowPlacement.Normal);
        }
    }

    /// <summary>What a click on an application in the dock does if it is open: show it, go to its next window, or put it away.</summary>
    /// <returns>False if the application has no window yet.</returns>
    public bool ShowApplication(string appId)
    {
        ManagedWindow[] windows = [.. _windows.Where(window => window.AppId == appId)];
        if (windows.Length == 0)
        {
            return false;
        }

        if (Active?.AppId != appId)
        {
            Activate(windows.LastOrDefault(IsVisible) ?? windows.LastOrDefault(window => window.Workspace == CurrentWorkspace) ?? windows[^1]);
        }
        else if (windows.Count(IsVisible) > 1)
        {
            Activate(windows.First(IsVisible));
        }
        else
        {
            Minimize(Active);
        }

        return true;
    }

    public void SwitchWorkspace(int workspace)
    {
        if (workspace is >= 0 and < WorkspaceCount && workspace != CurrentWorkspace)
        {
            _operation = null;
            CurrentWorkspace = workspace;
            OnChanged();
        }
    }

    public void MoveToWorkspace(ManagedWindow window, int workspace)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)workspace, (uint)WorkspaceCount);
        EndOperation(window);
        window.Workspace = workspace;
        OnChanged();
    }

    /// <summary>The mouse has taken hold of the title bar.</summary>
    public void BeginMove(ManagedWindow window, int pointerX, int pointerY)
    {
        Activate(window);
        _operation = new Operation(window, WindowEdges.None, pointerX, pointerY, GetBounds(window));
    }

    /// <summary>The mouse has taken hold of an edge or a corner.</summary>
    public void BeginResize(ManagedWindow window, WindowEdges edges, int pointerX, int pointerY)
    {
        Activate(window);
        _operation = new Operation(window, edges, pointerX, pointerY, GetBounds(window));
    }

    /// <summary>Follows the mouse until <see cref="EndOperation()"/>.</summary>
    public void Continue(int pointerX, int pointerY)
    {
        if (_operation is not { } operation || (!operation.HasMoved && pointerX == operation.X && pointerY == operation.Y))
        {
            return;
        }

        _operation = operation with { HasMoved = true };
        if (operation.Edges != WindowEdges.None)
        {
            Resize(operation, pointerX - operation.X, pointerY - operation.Y);
        }
        else
        {
            Move(operation, pointerX, pointerY);
        }

        OnChanged();
    }

    /// <summary>The mouse has let go. A window at the edge of the desktop fills the part that was shown.</summary>
    public void EndOperation()
    {
        if (_operation is not { } operation)
        {
            return;
        }

        _operation = null;
        if (operation.Snap != WindowPlacement.Normal)
        {
            // Later it returns to where it was before, not to the edge.
            operation.Window.NormalBounds = operation.Start;
            operation.Window.Placement = operation.Snap;
            OnChanged();
        }
    }

    private void EndOperation(ManagedWindow window)
    {
        if (_operation?.Window == window)
        {
            _operation = null;
        }
    }

    private void Move(Operation operation, int pointerX, int pointerY)
    {
        ManagedWindow window = operation.Window;
        WindowBounds start = operation.Start;
        if (window.Placement != WindowPlacement.Normal)
        {
            // Pulled away from its part, it gets its old size and stays under the pointer.
            WindowBounds normal = window.NormalBounds;
            int offset = (operation.X - start.X) * normal.Width / start.Width;
            start = normal with { X = operation.X - offset, Y = start.Y };
            window.Placement = WindowPlacement.Normal;
        }

        window.NormalBounds = KeepReachable(start with { X = start.X + pointerX - operation.X, Y = start.Y + pointerY - operation.Y });
        _operation = operation with { HasMoved = true, Start = start, Snap = FindSnap(pointerX, pointerY) };
    }

    private void Resize(Operation operation, int deltaX, int deltaY)
    {
        ManagedWindow window = operation.Window;
        WindowBounds start = operation.Start;
        (int left, int top, int right, int bottom) = (start.X, start.Y, start.Right, start.Bottom);
        if (operation.Edges.HasFlag(WindowEdges.Left))
        {
            left = Math.Min(left + deltaX, right - window.MinimumWidth);
        }

        if (operation.Edges.HasFlag(WindowEdges.Right))
        {
            right = Math.Max(right + deltaX, left + window.MinimumWidth);
        }

        if (operation.Edges.HasFlag(WindowEdges.Top))
        {
            top = Math.Clamp(top + deltaY, _workArea.Y, bottom - window.MinimumHeight);
        }

        if (operation.Edges.HasFlag(WindowEdges.Bottom))
        {
            bottom = Math.Max(bottom + deltaY, top + window.MinimumHeight);
        }

        window.Placement = WindowPlacement.Normal;
        window.NormalBounds = KeepReachable(new WindowBounds(left, top, right - left, bottom - top));
    }

    private WindowPlacement FindSnap(int x, int y)
    {
        bool isLeft = x < _workArea.X + SnapDistance;
        bool isRight = x >= _workArea.Right - SnapDistance;
        bool isTop = y < _workArea.Y + (_workArea.Height / 4);
        bool isBottom = y >= _workArea.Bottom - (_workArea.Height / 4);
        return (isLeft, isRight) switch
        {
            (true, _) => isTop ? WindowPlacement.TopLeft : isBottom ? WindowPlacement.BottomLeft : WindowPlacement.Left,
            (_, true) => isTop ? WindowPlacement.TopRight : isBottom ? WindowPlacement.BottomRight : WindowPlacement.Right,
            _ => y < _workArea.Y ? WindowPlacement.Maximized : WindowPlacement.Normal,
        };
    }

    private WindowBounds GetArea(WindowPlacement placement)
    {
        (int x, int y, int width, int height) = _workArea;
        int middleX = width / 2;
        int middleY = height / 2;
        return placement switch
        {
            WindowPlacement.FullScreen => Screen,
            WindowPlacement.Left => new WindowBounds(x, y, middleX, height),
            WindowPlacement.Right => new WindowBounds(x + middleX, y, width - middleX, height),
            WindowPlacement.TopLeft => new WindowBounds(x, y, middleX, middleY),
            WindowPlacement.TopRight => new WindowBounds(x + middleX, y, width - middleX, middleY),
            WindowPlacement.BottomLeft => new WindowBounds(x, y + middleY, middleX, height - middleY),
            WindowPlacement.BottomRight => new WindowBounds(x + middleX, y + middleY, width - middleX, height - middleY),
            _ => _workArea,
        };
    }

    private WindowBounds FitSize(WindowBounds bounds, ManagedWindow window) => bounds with
    {
        Width = Math.Max(Math.Min(bounds.Width, _workArea.Width), Math.Min(window.MinimumWidth, _workArea.Width)),
        Height = Math.Max(Math.Min(bounds.Height, _workArea.Height), Math.Min(window.MinimumHeight, _workArea.Height)),
    };

    private WindowBounds MoveInside(WindowBounds bounds) => bounds with
    {
        X = Math.Clamp(bounds.X, _workArea.X, Math.Max(_workArea.X, _workArea.Right - bounds.Width)),
        Y = Math.Clamp(bounds.Y, _workArea.Y, Math.Max(_workArea.Y, _workArea.Bottom - bounds.Height)),
    };

    /// <summary>Leaves enough of the title bar on the desktop to take hold of it again.</summary>
    private WindowBounds KeepReachable(WindowBounds bounds) => bounds with
    {
        X = Math.Clamp(bounds.X, _workArea.X + ReachableWidth - bounds.Width, Math.Max(_workArea.X, _workArea.Right - ReachableWidth)),
        Y = Math.Clamp(bounds.Y, _workArea.Y, Math.Max(_workArea.Y, _workArea.Bottom - TitleHeight)),
    };

    private void MoveInOrder(ManagedWindow window, int index)
    {
        if (_windows.Remove(window))
        {
            _windows.Insert(index, window);
        }
    }

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

    /// <param name="Window">The window under the mouse.</param>
    /// <param name="Edges">The edges that follow, or none for the whole window.</param>
    /// <param name="X">Where the pointer was at the beginning.</param>
    /// <param name="Y">Where the pointer was at the beginning.</param>
    /// <param name="Start">Where the window was at the beginning.</param>
    /// <param name="Snap">What it will fill.</param>
    /// <param name="HasMoved">False for a simple click, which changes nothing.</param>
    private sealed record Operation(
        ManagedWindow Window, WindowEdges Edges, int X, int Y, WindowBounds Start, WindowPlacement Snap = WindowPlacement.Normal, bool HasMoved = false);
}
