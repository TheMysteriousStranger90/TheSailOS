using System.Collections.Concurrent;
using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Tests.Applications.Web;

/// <summary>A page with its scripts and a browser that writes down what the page wants.</summary>
internal sealed class PageHarness : IPageHost, IDisposable
{
    private readonly long _memory = GC.GetTotalMemory(false);

    public PageHarness(string html, Uri? address = null, CookieJar? cookies = null, PageStorage? storage = null, bool runsScripts = true, bool isLocal = false)
    {
        Cookies = cookies ?? new CookieJar(TimeProvider.System);
        Page = WebPage.Parse(address ?? new Uri("https://example.com/a/b.html"), html, runsScripts);
        Page.IsLocal = isLocal;
        Runtime = new PageRuntime(Page, this, new PageServices(Cookies, storage ?? new PageStorage(), "it,en;q=0.7", TimeSpan.FromHours(2)), runsScripts) { Patience = 2000 };
        Runtime.Layout = Lay();
        Runtime.Start();
        Wait();
    }

    public CookieJar Cookies { get; }

    public WebPage Page { get; }

    public PageRuntime Runtime { get; }

    public ConcurrentQueue<PageRequest> Requests { get; } = new();

    public ConcurrentQueue<PageQuestion> Questions { get; } = new();

    /// <summary>What the reader answers.</summary>
    public string? Reply { get; set; } = "";

    /// <summary>A test must not take the memory of this machine.</summary>
    public long FreeMemory => _memory + (500L * 1024 * 1024) - GC.GetTotalMemory(false);

    public int Changes { get; private set; }

    /// <summary>What the element with the id <c>out</c> says.</summary>
    public string Output => Find("out").InnerText;

    public string Errors => string.Join('\n', Runtime.Messages.Where(static message => message.StartsWith("error", StringComparison.Ordinal)));

    public HtmlNode Find(string id) => Page.Root.Descendants.First(node => node["id"] == id);

    public PageHarness Wait()
    {
        // Idle for a moment only counts if it stays so: an answer from the network starts new work.
        Assert.True(SpinWait.SpinUntil(() => Runtime.IsIdle, TimeSpan.FromSeconds(60)));
        return this;
    }

    public PageHarness Click(string id)
    {
        Runtime.Click(Find(id), 5, 5, isNewTab: false);
        return Wait();
    }

    public PageHarness WaitFor(string output)
    {
        SpinWait.SpinUntil(() => Output == output, TimeSpan.FromSeconds(20));
        Assert.Equal(output, Output);
        return this;
    }

    public void Start(Action work) => new Thread(() => work(), 1024 * 1024) { IsBackground = true }.Start();

    public void NoteChange()
    {
        Changes++;
        Runtime.Layout = Lay();
    }

    public void Request(PageRequest request) => Requests.Enqueue(request);

    public PageLayout Lay() => Page.Lay(new SquareLetters(), 800, static _ => null);

    PageLayout? IPageHost.Lay() => Lay();

    public string? Ask(PageQuestion question, CancellationToken cancellation)
    {
        Questions.Enqueue(question);
        return Reply;
    }

    public void Log(string text)
    {
    }

    public void Dispose() => Runtime.Dispose();
}
