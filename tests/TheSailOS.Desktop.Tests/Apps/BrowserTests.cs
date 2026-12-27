using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Storage;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Desktop.Apps.Browser;
using TheSailOS.Desktop.Apps.Downloads;

namespace TheSailOS.Desktop.Tests.Apps;

/// <summary>Without a screen there are no fonts and so no layout; the pages themselves are tested in Core.</summary>
public sealed class BrowserTests : IDisposable
{
    private readonly WebServer _server = new();
    private readonly LoggedInDesktop _desktop = new("anna", TemporarySystem.AnnaPassword);

    public void Dispose()
    {
        _desktop.Dispose();
        _server.Dispose();
    }

    [Fact]
    public void Go_Pages_CanBeWalkedBackAndForth()
    {
        AddPage("/one", "One");
        AddPage("/two", "Two");
        BrowserTabViewModel tab = Open(out BrowserViewModel browser);
        Assert.True(tab.IsStart);
        Assert.False(tab.ReloadCommand.CanExecute(null));

        tab.AddressText = _server["/one"].AbsoluteUri;
        tab.Submit();
        LoggedInDesktop.WaitUntil(() => tab.Title == "One" && !tab.IsLoading);
        Assert.Equal("One", browser.WindowTitle);
        Assert.True(tab.IsInsecure);

        tab.Go(_server["/two"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Two" && !tab.IsLoading);
        Assert.False(tab.GoForwardCommand.CanExecute(null));

        tab.GoBack();
        LoggedInDesktop.WaitUntil(() => tab.Title == "One" && !tab.IsLoading);
        Assert.Equal(_server["/one"].AbsoluteUri, tab.AddressText);
        Assert.False(tab.GoBackCommand.CanExecute(null));
        tab.GoForward();
        LoggedInDesktop.WaitUntil(() => tab.Title == "Two" && !tab.IsLoading);

        // Going back needs no server.
        Assert.Equal(2, _server.Requests.Count);
    }

    [Fact]
    public void Go_NoSuchPage_SaysWhyAndTriesAgain()
    {
        BrowserTabViewModel tab = Open(out _);

        tab.Go(_server["/later"]);
        LoggedInDesktop.WaitUntil(() => tab.Error is not null);
        Assert.Contains("127.0.0.1", tab.Error, StringComparison.Ordinal);
        Assert.False(tab.HasPage);

        AddPage("/later", "Here now");
        tab.Reload();
        LoggedInDesktop.WaitUntil(() => tab.Title == "Here now");
        Assert.Null(tab.Error);
    }

    [Fact]
    public void Bookmarks_AndSeenPages_AreKept()
    {
        AddPage("/sea", "The sea");
        BrowserTabViewModel tab = Open(out BrowserViewModel browser);
        tab.Go(_server["/sea"]);
        LoggedInDesktop.WaitUntil(() => browser.HasVisits);

        _ = tab.ToggleBookmarkAsync();
        LoggedInDesktop.WaitUntil(() => tab.IsBookmarked);
        Assert.Equal("The sea", Assert.Single(browser.Bookmarks).Title);

        // What is a bookmark does not have to be there twice.
        Assert.False(browser.HasVisits);
        Assert.Single(_desktop.Test.Context.Runtime.Visits.Load(_desktop.Desktop.Session));

        browser.KeepsVisits = false;
        _ = browser.ClearVisitsAsync();
        LoggedInDesktop.WaitUntil(() => _desktop.Test.Context.Runtime.Visits.Load(_desktop.Desktop.Session).Count == 0);
        AddPage("/secret", "Secret");
        tab.Go(_server["/secret"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Secret" && !tab.IsLoading);
        Assert.Empty(_desktop.Test.Context.Runtime.Visits.Load(_desktop.Desktop.Session));
    }

    [Fact]
    public void Go_File_BecomesADownload()
    {
        byte[] file = [.. Enumerable.Range(0, 5000).Select(static i => (byte)i)];
        _server.Add("/boat.zip", file, "Content-Type: application/zip");
        AddPage("/one", "One");
        BrowserTabViewModel tab = Open(out _);
        tab.Go(_server["/one"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "One" && !tab.IsLoading);

        tab.Go(_server["/boat.zip"]);
        LoggedInDesktop.WaitUntil(() => _desktop.Desktop.Windows.Any(static window => window.Content is DownloadsViewModel));

        Assert.Equal(_server["/one"].AbsoluteUri, tab.AddressText);
        DownloadsViewModel downloads = _desktop.Desktop.Windows.Select(static window => window.Content).OfType<DownloadsViewModel>().Single();
        LoggedInDesktop.WaitUntil(() =>
        {
            downloads.Refresh();
            return downloads.Items is [{ IsDone: true }];
        });
        Assert.Equal("boat.zip", downloads.Items[0].Name);
        Assert.Equal(file, _desktop.Test.Volume.System.Files.ReadAllBytes(_desktop.Desktop.Session.Identity, SailPath.Parse("/Home/anna/Downloads/boat.zip")));

        downloads.Items[0].RemoveCommand.Execute(null);
        LoggedInDesktop.WaitUntil(() => downloads.IsEmpty);
        Assert.True(_desktop.Test.Volume.System.Store.FileExists(SailPath.Parse("/Home/anna/Downloads/boat.zip")));
    }

    [Fact]
    public void Tabs_EachHasItsOwnPage()
    {
        AddPage("/one", "One");
        AddPage("/two", "Two");
        BrowserTabViewModel first = Open(out BrowserViewModel browser);
        first.Go(_server["/one"]);
        browser.OpenInNewTab(_server["/two"]);
        LoggedInDesktop.WaitUntil(() => first.Title == "One" && browser.Tab!.Title == "Two");

        Assert.Equal(2, browser.Tabs.Count);
        Assert.NotSame(first, browser.Tab);
    }

    [Fact]
    public void Script_ChangesTheTitleAndTheAddress_BackDoesNotLoadAgain()
    {
        _server.Add("/app", "<title>App</title><button id=b onclick=\"history.pushState(1, '', '/app/2'); document.title = 'Second'\">x</button><script>onpopstate = e => { document.title = 'Back ' + e.state }</script>", "Content-Type: text/html");
        BrowserTabViewModel tab = Open(out _);
        tab.Go(_server["/app"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "App" && !tab.IsLoading && tab.Runtime!.IsIdle);

        tab.Runtime!.Click(tab.Runtime.Page.Root.Find("button")!, 1, 1, isNewTab: false);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Second" && tab.AddressText.EndsWith("/app/2", StringComparison.Ordinal));
        tab.GoBack();
        LoggedInDesktop.WaitUntil(() => tab.Runtime.Page.Title == "Back null");

        Assert.EndsWith("/app", tab.AddressText, StringComparison.Ordinal);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public void Script_SendsItsReaderOnForEver_ItEnds()
    {
        _server.Add("/loop", "<title>Loop</title><script>location.reload()</script>", "Content-Type: text/html");
        BrowserTabViewModel tab = Open(out _);

        tab.Go(_server["/loop"]);
        LoggedInDesktop.WaitUntil(() => _server.Requests.Count >= 9);
        Thread.Sleep(300);
        LoggedInDesktop.WaitUntil(() => !tab.IsLoading && tab.Runtime!.IsIdle);

        Assert.Equal(9, _server.Requests.Count);
        Assert.False(tab.GoBackCommand.CanExecute(null));
    }

    [Fact]
    public void Cookies_AreThereAfterTheNextLogin_UntilTheyAreDeleted()
    {
        _server.Add("/one", "<title>One</title>", "Content-Type: text/html", "Set-Cookie: user=42; Max-Age=9999; HttpOnly", "Set-Cookie: short=1");
        AddPage("/two", "Two");
        BrowserTabViewModel tab = Open(out BrowserViewModel browser);
        tab.Go(_server["/one"]);
        CookieList kept = _desktop.Test.Context.Runtime.Cookies;
        LoggedInDesktop.WaitUntil(() => kept.Load(_desktop.Desktop.Session).Count == 1);
        Assert.Equal(("user", "42", true), kept.Load(_desktop.Desktop.Session)[0] is var cookie ? (cookie.Name, cookie.Value, cookie.IsHidden) : default);

        tab.Go(_server["/two"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Two" && !tab.IsLoading);
        Assert.Contains("Cookie: user=42; short=1\n", _server.Requests.Last(), StringComparison.Ordinal);

        _ = browser.ClearCookiesAsync();
        LoggedInDesktop.WaitUntil(() => kept.Load(_desktop.Desktop.Session).Count == 0);
        tab.Reload();
        LoggedInDesktop.WaitUntil(() => _server.Requests.Count == 3);
        Assert.DoesNotContain("Cookie", _server.Requests.Last(), StringComparison.Ordinal);
    }

    [Fact]
    public void Form_IsSentAgain_OnlyIfTheUserWantsIt()
    {
        _server.Add("/form", "<title>Form</title><form method=post action=/done><input name=a value='1 ü'><button name=b value=2>Send</button></form>", "Content-Type: text/html");
        AddPage("/done", "Done");
        BrowserTabViewModel tab = Open(out _);
        tab.Go(_server["/form"]);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Form" && !tab.IsLoading);

        tab.Runtime!.Click(tab.Runtime.Page.Root.Find("button")!, 1, 1, isNewTab: false);
        LoggedInDesktop.WaitUntil(() => tab.Title == "Done" && !tab.IsLoading);
        Assert.EndsWith("\n\na=1+%C3%BC&b=2", _server.Requests.Last(), StringComparison.Ordinal);

        tab.Reload();
        LoggedInDesktop.WaitUntil(() => tab.Question is not null);
        tab.Question!.Refuse();
        LoggedInDesktop.WaitUntil(() => !tab.IsLoading);
        Assert.Equal((2, "Done"), (_server.Requests.Count, tab.Title));
        tab.Reload();
        LoggedInDesktop.WaitUntil(() => tab.Question is not null);
        tab.Question!.Accept();
        LoggedInDesktop.WaitUntil(() => _server.Requests.Count == 3 && !tab.IsLoading);
    }

    [Fact]
    public void Question_OfAScript_WaitsForTheAnswer()
    {
        _server.Add("/ask", "<title>Ask</title><script>document.title = prompt('Who?', 'me') + confirm('Sure?')</script>", "Content-Type: text/html");
        BrowserTabViewModel tab = Open(out _);
        tab.Go(_server["/ask"]);

        LoggedInDesktop.WaitUntil(() => tab.Question is not null);
        PageQuestionViewModel first = tab.Question!;
        Assert.Equal(("127.0.0.1 says", "Who?", "me", true), (first.Title, first.Text, first.Value, first.HasField));
        first.Value = "you";
        first.Accept();
        LoggedInDesktop.WaitUntil(() => tab.Question is not null && tab.Question != first);
        tab.Question!.Refuse();
        LoggedInDesktop.WaitUntil(() => tab.Runtime!.Page.Title == "youfalse");
    }

    [Theory]
    [InlineData("https://duckduckgo.com/l/?uddg=https%3A%2F%2Fexample.com%2Fa%3Fb%3Dc&rut=1", "https://example.com/a?b=c")]
    [InlineData("https://duckduckgo.com/l/?uddg=javascript%3Aalert(1)", "https://duckduckgo.com/l/?uddg=javascript%3Aalert(1)")]
    [InlineData("https://example.com/l/?uddg=https%3A%2F%2Fevil.com", "https://example.com/l/?uddg=https%3A%2F%2Fevil.com")]
    public void Unwrap_SearchResult_LeadsToThePage(string address, string expected) =>
        Assert.Equal(expected, WebSearch.Unwrap(new Uri(address)).AbsoluteUri);

    [Theory]
    [InlineData("/Home/anna/sea.jpg", "/Home/anna/sea.png")]
    [InlineData("/Home/anna/sea.two.JPEG", "/Home/anna/sea.two.png")]
    [InlineData("/Home/anna/sea.png", "/Home/anna/sea.png")]
    public void GetSavePath_Photo_IsNotOverwritten(string path, string expected) =>
        Assert.Equal(expected, TheSailOS.Desktop.Apps.Paint.PictureFile.GetSavePath(SailPath.Parse(path)).Value);

    private void AddPage(string path, string title) => _server.Add(path, $"<title>{title}</title><p>ahoy", "Content-Type: text/html");

    private BrowserTabViewModel Open(out BrowserViewModel browser)
    {
        browser = _desktop.Open<BrowserViewModel>("browser");
        return browser.Tab!;
    }
}
