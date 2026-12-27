using TheSailOS.Core.Windowing;

namespace TheSailOS.Core.Tests.Windowing;

public sealed class WindowManagerTests
{
    private static readonly WindowBounds s_area = new(0, 70, 1280, 630);

    private readonly WindowManager _manager = new(s_area);

    [Fact]
    public void Open_ManyWindows_StayWithinTheWorkArea()
    {
        for (int i = 0; i < 20; i++)
        {
            WindowBounds bounds = _manager.GetBounds(_manager.Open("a", 700, 420));

            Assert.True(bounds.X >= s_area.X && bounds.Right <= s_area.Right && bounds.Y >= s_area.Y && bounds.Bottom <= s_area.Bottom, $"{bounds}");
        }
    }

    [Fact]
    public void Open_LargerThanTheDesktop_IsMadeSmaller() =>
        Assert.Equal(s_area, _manager.GetBounds(_manager.Open("a", 5000, 5000)));

    [Fact]
    public void Activate_LowerWindow_ComesToTheFront()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        ManagedWindow second = _manager.Open("b", 300, 200);
        Assert.Same(second, _manager.Active);

        _manager.Activate(first);

        Assert.Equal([second, first], _manager.Windows);
        Assert.Same(first, _manager.Active);
    }

    [Fact]
    public void ToggleFullScreen_Window_CoversTheBarsAndComesBack()
    {
        var screen = new WindowBounds(0, 0, 1280, 800);
        _manager.Screen = screen;
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.Place(window, WindowPlacement.Left);

        _manager.ToggleFullScreen(window);
        Assert.Equal(screen, _manager.GetBounds(window));
        Assert.True(_manager.IsFullScreen);

        // With another window over it the bars would still lie on its contents.
        ManagedWindow other = _manager.Open("b", 300, 200);
        Assert.True(_manager.IsFullScreen);
        _manager.SwitchWorkspace(1);
        Assert.False(_manager.IsFullScreen);
        _manager.SwitchWorkspace(0);
        _manager.Close(other);
        Assert.True(_manager.IsFullScreen);

        _manager.Lower(window);
        Assert.Equal(WindowPlacement.Left, window.Placement);
        Assert.False(_manager.IsFullScreen);
    }

    [Fact]
    public void Screen_GetsAnotherSize_AWindowThatFillsItFollows()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.ToggleFullScreen(window);

        _manager.Screen = new WindowBounds(0, 0, 1920, 1080);

        Assert.Equal(new WindowBounds(0, 0, 1920, 1080), _manager.GetBounds(window));
    }

    [Fact]
    public void Minimize_ActiveWindow_ActivatesTheNextOne()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        ManagedWindow second = _manager.Open("b", 300, 200);

        _manager.Minimize(second);
        Assert.Same(first, _manager.Active);

        _manager.Minimize(first);
        Assert.Null(_manager.Active);
    }

    [Fact]
    public void Move_ByTheTitle_FollowsThePointer()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        WindowBounds before = _manager.GetBounds(window);

        Drag(window, 400, 300, 450, 320);

        Assert.Equal(before with { X = before.X + 50, Y = before.Y + 20 }, _manager.GetBounds(window));
    }

    [Theory]
    [InlineData(-5000, -5000)]
    [InlineData(5000, 5000)]
    public void Move_FarAway_LeavesTheTitleWithinReach(int x, int y)
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.BeginMove(window, 400, 300);
        _manager.Continue(x, y);

        WindowBounds bounds = _manager.GetBounds(window);

        Assert.InRange(bounds.Y, s_area.Y, s_area.Bottom - WindowManager.TitleHeight);
        Assert.InRange(bounds.X, s_area.X - bounds.Width + 100, s_area.Right - 100);
    }

    [Theory]
    [InlineData(3, 400, WindowPlacement.Left)]
    [InlineData(1279, 400, WindowPlacement.Right)]
    [InlineData(3, 90, WindowPlacement.TopLeft)]
    [InlineData(1279, 690, WindowPlacement.BottomRight)]
    [InlineData(600, 20, WindowPlacement.Maximized)]
    [InlineData(600, 400, WindowPlacement.Normal)]
    public void Move_ToAnEdge_ShowsAndThenTakesThePart(int x, int y, WindowPlacement expected)
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        WindowBounds before = _manager.GetBounds(window);
        _manager.BeginMove(window, 400, 300);
        _manager.Continue(x, y);
        WindowBounds? preview = _manager.SnapPreview;

        _manager.EndOperation();

        Assert.Equal(expected, window.Placement);
        Assert.Equal(expected != WindowPlacement.Normal, preview is not null);
        Assert.Null(_manager.SnapPreview);
        if (preview is not null)
        {
            Assert.Equal(preview, _manager.GetBounds(window));
            _manager.Place(window, WindowPlacement.Normal);
            Assert.Equal(before, _manager.GetBounds(window));
        }
    }

    [Fact]
    public void Move_MaximizedWindow_GetsItsSizeBackUnderThePointer()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.ToggleMaximized(window);

        _manager.BeginMove(window, 640, 80);
        _manager.Continue(700, 300);

        WindowBounds bounds = _manager.GetBounds(window);
        Assert.Equal((300, 200), (bounds.Width, bounds.Height));
        Assert.True(bounds.Contains(700, bounds.Y + 5), $"{bounds}");
    }

    [Fact]
    public void BeginMove_ClickWithoutMovement_KeepsAMaximizedWindow()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.ToggleMaximized(window);

        Drag(window, 640, 80, 640, 80);

        Assert.Equal(WindowPlacement.Maximized, window.Placement);
    }

    [Theory]
    [InlineData(WindowEdges.Right | WindowEdges.Bottom, 50, 30, 0, 0, 50, 30)]
    [InlineData(WindowEdges.Left | WindowEdges.Top, -50, -30, -50, -30, 50, 30)]
    [InlineData(WindowEdges.Right, 50, 30, 0, 0, 50, 0)]
    public void Resize_AnEdge_MovesOnlyThisEdge(WindowEdges edges, int deltaX, int deltaY, int x, int y, int width, int height)
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        WindowBounds before = _manager.GetBounds(window);

        _manager.BeginResize(window, edges, 500, 400);
        _manager.Continue(500 + deltaX, 400 + deltaY);

        Assert.Equal(new WindowBounds(before.X + x, before.Y + y, before.Width + width, before.Height + height), _manager.GetBounds(window));
    }

    [Theory]
    [InlineData(WindowEdges.Right | WindowEdges.Bottom, -900)]
    [InlineData(WindowEdges.Left | WindowEdges.Top, 900)]
    public void Resize_TooSmall_StopsAtTheMinimumWithoutPushingTheWindow(WindowEdges edges, int delta)
    {
        ManagedWindow window = _manager.Open("a", 300, 200, minimumWidth: 250, minimumHeight: 170);
        WindowBounds before = _manager.GetBounds(window);

        _manager.BeginResize(window, edges, 500, 400);
        _manager.Continue(500 + delta, 400 + delta);

        WindowBounds bounds = _manager.GetBounds(window);
        Assert.Equal((250, 170), (bounds.Width, bounds.Height));
        Assert.Equal(edges.HasFlag(WindowEdges.Left) ? (before.Right, before.Bottom) : (before.X, before.Y), edges.HasFlag(WindowEdges.Left) ? (bounds.Right, bounds.Bottom) : (bounds.X, bounds.Y));
    }

    [Fact]
    public void Close_WhileDragged_EndsTheDrag()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.BeginMove(window, 400, 300);

        _manager.Close(window);
        _manager.Continue(0, 0);
        _manager.EndOperation();

        Assert.Empty(_manager.Windows);
        Assert.Null(_manager.SnapPreview);
    }

    [Fact]
    public void SwitchWorkspace_ShowsOnlyItsWindows_AndActivateGoesThere()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        _manager.SwitchWorkspace(2);
        Assert.Null(_manager.Active);
        ManagedWindow second = _manager.Open("b", 300, 200);

        Assert.False(_manager.IsVisible(first));
        Assert.True(_manager.IsVisible(second));

        _manager.Activate(first);
        Assert.Equal(0, _manager.CurrentWorkspace);

        _manager.MoveToWorkspace(first, 2);
        Assert.Null(_manager.Active);
        _manager.SwitchWorkspace(99);
        Assert.Equal(0, _manager.CurrentWorkspace);
    }

    [Fact]
    public void ShowApplication_ClickedAgainAndAgain_ShowsAndHidesIt()
    {
        Assert.False(_manager.ShowApplication("a"));
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.Open("b", 300, 200);

        _manager.ShowApplication("a");
        Assert.Same(window, _manager.Active);
        _manager.ShowApplication("a");
        Assert.True(window.IsMinimized);
        _manager.ShowApplication("a");
        Assert.Same(window, _manager.Active);
    }

    [Fact]
    public void ShowApplication_SeveralWindows_GoesRound()
    {
        ManagedWindow[] windows = [_manager.Open("a", 300, 200), _manager.Open("a", 300, 200), _manager.Open("a", 300, 200)];
        var seen = new HashSet<ManagedWindow?>();
        for (int i = 0; i < 3; i++)
        {
            _manager.ShowApplication("a");
            seen.Add(_manager.Active);
        }

        Assert.Equal(windows.Length, seen.Count);
    }

    [Fact]
    public void WorkArea_Smaller_BringsWindowsBack()
    {
        ManagedWindow window = _manager.Open("a", 900, 500);
        Drag(window, 600, 200, 1200, 500);

        _manager.WorkArea = new WindowBounds(0, 60, 640, 250);

        WindowBounds bounds = _manager.GetBounds(window);
        Assert.Equal(_manager.WorkArea, bounds);
    }

    private void Drag(ManagedWindow window, int fromX, int fromY, int toX, int toY)
    {
        _manager.BeginMove(window, fromX, fromY);
        _manager.Continue(toX, toY);
        _manager.EndOperation();
    }
}
