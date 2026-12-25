using TheSailOS.Core.Windowing;

namespace TheSailOS.Core.Tests.Windowing;

public sealed class WindowSwitcherTests
{
    private readonly WindowManager _manager = new(new WindowBounds(0, 0, 1000, 700));
    private readonly WindowSwitcher _switcher;

    public WindowSwitcherTests() => _switcher = new WindowSwitcher(_manager);

    [Fact]
    public void Move_Once_GoesBackToTheLastWindow()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        ManagedWindow second = _manager.Open("b", 300, 200);

        Switch(1);
        Assert.Same(first, _manager.Active);
        Switch(1);
        Assert.Same(second, _manager.Active);
    }

    [Fact]
    public void Move_PastTheEnd_StartsAgain()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        _manager.Open("b", 300, 200);
        _manager.Open("c", 300, 200);

        _switcher.Move(1);
        _switcher.Move(1);
        Assert.Same(first, _switcher.Selected);
        _switcher.Move(1);
        Assert.Same(_manager.Active, _switcher.Selected);
        _switcher.Move(-1);
        Assert.Same(first, _switcher.Selected);
    }

    [Fact]
    public void Move_AllMinimized_OffersThemFromTheFirst()
    {
        ManagedWindow window = _manager.Open("a", 300, 200);
        _manager.Minimize(window);

        Switch(1);

        Assert.Same(window, _manager.Active);
    }

    [Fact]
    public void Move_WithoutWindows_StaysClosed()
    {
        _manager.Open("a", 300, 200);
        _manager.SwitchWorkspace(1);

        _switcher.Move(1);

        Assert.False(_switcher.IsOpen);
        _switcher.Accept();
        Assert.Null(_manager.Active);
    }

    [Fact]
    public void Accept_WindowClosedMeanwhile_DoesNothing()
    {
        ManagedWindow first = _manager.Open("a", 300, 200);
        ManagedWindow second = _manager.Open("b", 300, 200);
        _switcher.Move(1);

        _manager.Close(first);
        _switcher.Accept();

        Assert.Same(second, _manager.Active);
    }

    private void Switch(int step)
    {
        _switcher.Move(step);
        _switcher.Accept();
    }
}
