using System.Net.WebSockets;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Network.Remote.Screen;
using TheSailOS.Core.Tests.Users;

namespace TheSailOS.Core.Tests.Network.Remote.Screen;

public sealed class DesktopServerTests : IDisposable
{
    private const int Width = 320;
    private const int Height = 200;
    private readonly RemoteHarness _harness = new(RemoteProtocol.Desktop);
    private readonly int[] _pixels = [.. Enumerable.Range(0, Width * Height).Select(static i => unchecked((int)0xFF000000) | (i * 77))];

    private RemoteScreen Screen => _harness.Shell.Runtime.Screen;

    public void Dispose() => _harness.Dispose();

    [Fact]
    public async Task Browser_AfterLogin_SeesTheDesktopAndWorksWithIt()
    {
        StartDesktop("anna");
        using DesktopBrowser browser = await OpenAsync("anna", TemporarySystem.AnnaPassword);
        RemoteHarness.Wait(Screen.TakeWantsAll);
        Screen.Present(_pixels, new ScreenArea(0, 0, Width, Height));
        await browser.ReadUntilAsync(() => browser.Screen.Pixels.AsSpan().SequenceEqual(_pixels));
        Assert.Contains(_harness.Access.Connections, static connection => connection is { Protocol: RemoteProtocol.Desktop, UserName: "anna" });

        Screen.SetCursor("text");
        Screen.SetClipboard("copied on the desktop");
        await browser.ReadUntilAsync(() => browser is { Cursor: "text", Clipboard: "copied on the desktop" });

        await browser.SendClipboardAsync("from outside");
        await browser.SendKeyAsync("KeyV", "", modifiers: 2);
        var input = new List<ScreenInput>();
        RemoteHarness.Wait(() =>
        {
            input.AddRange(Screen.TakeInput());
            return input.Count == 2;
        });
        Assert.Equal([new ScreenInput(ScreenInputKind.Clipboard, Text: "from outside"), new ScreenInput(ScreenInputKind.Key, Modifiers: 2, Code: "KeyV")], input);
    }

    [Fact]
    public async Task Browser_ScreenGetsAnotherSize_GoesOn()
    {
        StartDesktop("anna");
        using DesktopBrowser browser = await OpenAsync("anna", TemporarySystem.AnnaPassword);
        await browser.ReadUntilAsync(() => browser.Screen.Pixels.Length == Width * Height);

        int[] larger = [.. Enumerable.Range(0, 3 * Width * Height).Select(static i => unchecked((int)0xFF000000) | i)];
        Screen.Open(3 * Width, Height);
        Screen.Present(larger, new ScreenArea(0, 0, 3 * Width, Height));

        await browser.ReadUntilAsync(() => browser.Screen.Pixels.AsSpan().SequenceEqual(larger));
        await browser.SendMouseAsync(2 * Width, 5, buttons: 1);
        RemoteHarness.Wait(() => Screen.TakeInput().Any(static input => input is { Kind: ScreenInputKind.Mouse, Buttons: 1 }));
    }

    [Fact]
    public async Task Browser_ViewOnly_ChangesNothing()
    {
        _harness.Shell.System.Settings.Set(DesktopServer.ViewOnlySetting, 1);
        StartDesktop("anna");
        using DesktopBrowser browser = await OpenAsync("anna", TemporarySystem.AnnaPassword);
        await browser.ReadUntilAsync(() => browser.IsViewOnly);
        await browser.SendKeyAsync("KeyA", "a");

        // The answer to this message comes after the key was handled.
        Screen.Present(_pixels, new ScreenArea(0, 0, Width, Height));
        await browser.ReadUntilAsync(() => browser.Screen.Pixels.AsSpan().SequenceEqual(_pixels));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Empty(Screen.TakeInput());
    }

    [Fact]
    public async Task Browser_DisconnectedAtTheMachine_NeedsThePasswordAgain()
    {
        StartDesktop("anna");
        using DesktopBrowser browser = await OpenAsync("anna", TemporarySystem.AnnaPassword);
        await browser.ReadUntilAsync(() => browser.Screen.Pixels.Length > 0);
        RemoteConnection connection = Assert.Single(_harness.Access.Connections);
        _harness.Access.Disconnect(_harness.Shell.System.Users.Get("anna").Identity, connection.Id);

        await browser.ReadUntilAsync(() => browser.EndReason is not null || !Screen.IsWatched);
        Assert.False(Screen.IsWatched);
        RemoteHarness.Wait(() => _harness.Access.Connections.Count == 0);
    }

    [Fact]
    public async Task Browser_ForeignPageOrOtherUser_SeesNothing()
    {
        StartDesktop("root");
        await Assert.ThrowsAsync<WebSocketException>(() => OpenAsync("root", TemporarySystem.AdminPassword, "https://evil.example"));
        Assert.False(Screen.IsWatched);

        using DesktopBrowser browser = await OpenAsync("anna", TemporarySystem.AnnaPassword);
        await browser.ReadUntilAsync(() => browser.EndReason == (int)ScreenEnd.OtherUser);
        Assert.Empty(browser.Screen.Pixels);
        Assert.False(Screen.IsWatched);
    }

    [Fact]
    public void Page_AllLanguages_HaveATextForEachEnd()
    {
        foreach (string language in new[] { "en", "ru", "it" })
        {
            Assert.Equal(Enum.GetValues<ScreenEnd>().Length - 1, DesktopTexts.For(StatusTexts.For(language)).Ends.Count);
        }

        string page = DesktopPage.Create(StatusTexts.For("en"), "<b>\"");
        Assert.Contains("&lt;b&gt;&quot;", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", page, StringComparison.Ordinal);
    }

    private void StartDesktop(string userName)
    {
        Screen.Open(Width, Height);
        Screen.SetOwner(userName);
    }

    private Task<DesktopBrowser> OpenAsync(string name, string password, string? origin = null) =>
        DesktopBrowser.OpenAsync(_harness.Port, _harness.Shell.Runtime.Certificate.Fingerprint!, name, password, origin);
}
