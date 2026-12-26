using Avalonia.Input;
using TheSailOS.AvaloniaBackend.Platform;

namespace TheSailOS.AvaloniaBackend.Tests.Platform;

/// <summary>What the router makes of the events is tested with a real window in the screen tests.</summary>
public sealed class InputBufferTests
{
    [Fact]
    public void Dispatch_ClickDuringASlowFrame_KeepsPressAndRelease()
    {
        var buffer = new InputBuffer();
        buffer.SetPointer(10, 10, PointerButtons.None, KeyModifiers.None);
        buffer.SetPointer(10, 10, PointerButtons.Left, KeyModifiers.None);
        buffer.SetPointer(10, 10, PointerButtons.None, KeyModifiers.None);
        buffer.PressKey(Key.A, KeyModifiers.Shift, "A");

        Assert.Equal(["10,10 None", "10,10 Left", "10,10 None", "Shift", "A 'A'"], Take(buffer));
        Assert.Empty(Take(buffer));
    }

    /// <summary>Alt+Tab ends when Alt is released, however short it was. Nobody has looked at the keyboard meanwhile.</summary>
    [Fact]
    public void PressKey_AltWasDownBetweenTwoLooks_ReportsItsRelease()
    {
        var buffer = new InputBuffer();
        buffer.SetModifiers(KeyModifiers.None);
        buffer.PressKey(Key.Tab, KeyModifiers.Alt, null);
        buffer.PressKey(Key.LWin, KeyModifiers.None, null);
        buffer.PressKey(Key.W, KeyModifiers.Alt, null);
        buffer.SetModifiers(KeyModifiers.None);

        Assert.Equal(["Alt", "Tab ''", "None", "LWin ''", "Alt", "W ''", "None"], Take(buffer));
    }

    [Fact]
    public void Dispatch_ManyMovements_KeepsOnlyTheLastPlace()
    {
        var buffer = new InputBuffer();
        for (int x = 1; x <= 50; x++)
        {
            buffer.SetPointer(x, 0, PointerButtons.None, KeyModifiers.None);
        }

        buffer.SetPointer(50, 0, PointerButtons.Left, KeyModifiers.None);
        for (int x = 51; x <= 90; x++)
        {
            buffer.SetPointer(x, 0, PointerButtons.Left, KeyModifiers.None);
        }

        List<string> events = Take(buffer);

        // The button goes down exactly where the pointer was then, and a drag ends where it ended.
        Assert.True(events.Count <= 6, $"{events.Count} events are left.");
        Assert.Contains("50,0 Left", events);
        Assert.Equal("90,0 Left", events[^1]);
    }

    [Fact]
    public void Dispatch_WheelTurns_AreAddedUp()
    {
        var buffer = new InputBuffer();
        buffer.Scroll(1, KeyModifiers.None);
        buffer.Scroll(2, KeyModifiers.None);
        buffer.Scroll(-1, KeyModifiers.Control);

        Assert.Equal(["wheel 3", "wheel -1"], Take(buffer));
    }

    [Fact]
    public void Dispatch_LeftHandedWithReversedWheel_SwapsButtonsAndDirection()
    {
        var buffer = new InputBuffer { IsLeftHanded = true, IsScrollReversed = true };
        buffer.SetPointer(1, 1, PointerButtons.Left, KeyModifiers.None);
        buffer.SetPointer(1, 1, PointerButtons.Right | PointerButtons.Middle, KeyModifiers.None);
        buffer.Scroll(3, KeyModifiers.None);

        Assert.Equal(["1,1 Right", "1,1 Left, Middle", "wheel -3"], Take(buffer));
    }

    [Fact]
    public void SetPointer_SameState_IsNoEvent()
    {
        var buffer = new InputBuffer();
        buffer.SetPointer(5, 5, PointerButtons.None, KeyModifiers.None);
        Take(buffer);

        buffer.SetPointer(5, 5, PointerButtons.None, KeyModifiers.None);

        Assert.Empty(Take(buffer));
    }

    private static List<string> Take(InputBuffer buffer) => [.. buffer.Take().Select(item => item.Kind switch
    {
        InputEventKind.Pointer => $"{item.X},{item.Y} {item.Buttons}",
        InputEventKind.Scroll => $"wheel {item.Lines}",
        InputEventKind.Modifiers => $"{item.Modifiers}",
        _ => $"{item.Key} '{item.Text}'",
    })];
}
