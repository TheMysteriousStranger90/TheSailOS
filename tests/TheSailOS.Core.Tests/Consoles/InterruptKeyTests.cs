using TheSailOS.Core.Consoles;

namespace TheSailOS.Core.Tests.Consoles;

public sealed class InterruptKeyTests
{
    [Theory]
    [InlineData(ConsoleKey.C, false, true, true)]
    [InlineData(ConsoleKey.C, true, true, false)] // the right Alt key
    [InlineData(ConsoleKey.C, true, false, false)]
    [InlineData(ConsoleKey.C, false, false, false)]
    [InlineData(ConsoleKey.D, false, true, false)]
    public void IsPressed_Key_IsOnlyCtrlC(ConsoleKey key, bool isAlt, bool isControl, bool expected) =>
        Assert.Equal(expected, InterruptKey.IsPressed(new ConsoleKeyInfo('c', key, shift: false, isAlt, isControl)));
}
