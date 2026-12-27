using TheSailOS.Core.Network.Remote.Screen;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

public sealed class RemoteScreenTests
{
    private const int Width = 200;
    private const int Height = 100;
    private static readonly ScreenArea s_all = new(0, 0, Width, Height);
    private readonly RemoteScreen _screen = new();
    private readonly int[] _pixels = new int[Width * Height];

    public RemoteScreenTests()
    {
        _screen.Open(Width, Height);
        _screen.SetOwner("anna");
    }

    [Fact]
    public void Connect_WithoutADesktopOrForSomebodyElse_IsRefused()
    {
        Assert.Equal((null, ScreenEnd.NoDesktop), new RemoteScreen().Connect("anna"));
        Assert.Equal((null, ScreenEnd.OtherUser), _screen.Connect("root"));
        Assert.False(_screen.IsWatched);

        // At the login everybody with an account may look.
        _screen.SetOwner(null);
        Assert.NotNull(_screen.Connect("root").Viewer);
    }

    [Fact]
    public void SetOwner_SomebodyElseLogsIn_EndsTheViewerBeforeAnythingIsSeen()
    {
        _screen.SetOwner(null);
        ScreenViewer viewer = _screen.Connect("anna").Viewer!;
        _screen.AddInput(viewer, new ScreenInput(ScreenInputKind.Key, Code: "KeyA", Text: "a"));
        _screen.SetOwner("root");
        _screen.Present(_pixels, s_all);

        Assert.Equal(ScreenEnd.OtherUser, viewer.EndReason);
        Assert.Empty(TakeChanges(viewer));

        // What was typed for one must not reach the other.
        Assert.NotNull(_screen.Connect("root").Viewer);
        Assert.Empty(_screen.TakeInput());
    }

    [Fact]
    public void Connect_TheSameUserAgain_ReplacesTheOlderBrowser()
    {
        ScreenViewer first = _screen.Connect("anna").Viewer!;
        ScreenViewer second = _screen.Connect("Anna").Viewer!;

        Assert.Equal(ScreenEnd.Replaced, first.EndReason);
        first.End(ScreenEnd.Disconnected);
        Assert.Equal(ScreenEnd.None, second.EndReason);
        Assert.True(_screen.IsWatched);

        _screen.Close();
        Assert.Equal(ScreenEnd.NoDesktop, second.EndReason);
    }

    /// <summary>Somebody chooses another resolution while the desktop is watched.</summary>
    [Fact]
    public void Open_WithAnotherSizeWhileSomebodyWatches_GivesEverythingAgain()
    {
        ScreenViewer viewer = _screen.Connect("anna").Viewer!;
        _screen.TakeWantsAll();

        _screen.Open(Width, 2 * Height);
        Assert.True(_screen.TakeWantsAll());
        var all = new ScreenArea(0, 0, Width, 2 * Height);
        _screen.Present(new int[2 * Width * Height], all);

        // The viewer does not know the new size yet.
        var areas = new List<ScreenArea>();
        Assert.True(_screen.TakeChanges(viewer, (Width, Height), areas).IsEmpty);
        Assert.Empty(areas);
        Assert.Equal(2 * Width * Height, _screen.TakeChanges(viewer, (Width, 2 * Height), areas).Length);
        Assert.Equal(all, Assert.Single(areas));
        Assert.Equal(ScreenEnd.None, viewer.EndReason);
    }

    [Fact]
    public void TakeChanges_AfterPresent_CoversWhatHasChangedOnce()
    {
        ScreenViewer viewer = _screen.Connect("anna").Viewer!;
        Assert.True(_screen.TakeWantsAll());
        Assert.False(_screen.TakeWantsAll());
        _screen.Present(_pixels, s_all);
        Assert.Equal([s_all], TakeChanges(viewer));
        Assert.Empty(TakeChanges(viewer));

        _screen.Present(_pixels, new ScreenArea(190, 90, 50, 50)); // reaches out of the screen
        _screen.Present(_pixels, new ScreenArea(3, 15, 2, 2));
        Assert.Equal([new ScreenArea(0, 0, 64, 32), new ScreenArea(128, 80, 72, 20)], TakeChanges(viewer));
    }

    [Fact]
    public void AddInput_ManyMovements_KeepsTheLastAndEveryClick()
    {
        ScreenViewer viewer = _screen.Connect("anna").Viewer!;
        foreach ((int x, int buttons) in new[] { (1, 0), (2, 0), (3, 1), (4, 1), (5, 0) })
        {
            _screen.AddInput(viewer, new ScreenInput(ScreenInputKind.Mouse, X: x, Buttons: buttons));
        }

        Assert.Equal([2, 4, 5], _screen.TakeInput().Select(static input => input.X));
        Assert.Empty(_screen.TakeInput());
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(new byte[] { 3, 0, 200, 65 })]
    [InlineData(new byte[] { 3, 0, 0 })]
    [InlineData(new byte[] { 99, 1, 1 })]
    public void Read_Nonsense_IsIgnored(byte[] message) => Assert.Null(ScreenInputReader.Read(message));

    [Fact]
    public void Read_Messages_AreUnderstood()
    {
        Assert.Equal(new ScreenInput(ScreenInputKind.Mouse, X: 258, Y: 3, Buttons: 1, Modifiers: 5), ScreenInputReader.Read([1, 2, 1, 3, 0, 1, 5]));
        Assert.Equal(new ScreenInput(ScreenInputKind.Wheel, Lines: -2, Modifiers: 2), ScreenInputReader.Read([2, 254, 2]));
        Assert.Equal(new ScreenInput(ScreenInputKind.Key, Modifiers: 1, Code: "KeyQ", Text: "Й"), ScreenInputReader.Read([3, 1, 4, .. "KeyQЙ"u8]));
        Assert.Equal(new ScreenInput(ScreenInputKind.Clipboard, Text: "a\nb"), ScreenInputReader.Read([4, .. "a\r\nb"u8]));
    }

    private List<ScreenArea> TakeChanges(ScreenViewer viewer)
    {
        var areas = new List<ScreenArea>();
        _screen.TakeChanges(viewer, (Width, Height), areas);
        return areas;
    }
}
