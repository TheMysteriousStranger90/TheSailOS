using TheSailOS.Core.Applications.Web;
using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Processes;
using TheSailOS.Core.Security;

namespace TheSailOS.Desktop.Apps.Browser;

/// <summary>Brings what one page wants to its tab, from the threads of its scripts to the one that draws.</summary>
internal sealed class PageHost(BrowserTabViewModel tab, WebPage page, DesktopContext context) : IPageHost
{
    private readonly SynchronizationContext _ui = SynchronizationContext.Current ?? new SynchronizationContext();
    private int _isNoted;

    public long FreeMemory => context.Runtime.Probe.FreeMemory;

    public void Start(Action work) => context.Runtime.Processes.Start("browser", Identity.SystemName, ProcessKind.Service, _ => work());

    public void NoteChange()
    {
        // Scripts change a page many times before it is drawn once.
        if (Interlocked.Exchange(ref _isNoted, 1) == 0)
        {
            Tell(() =>
            {
                Volatile.Write(ref _isNoted, 0);
                tab.ShowNewState();
            });
        }
    }

    public void Request(PageRequest request) => Tell(() => tab.Handle(request));

    public PageLayout? Lay() => tab.LayForScript(page);

    public string? Ask(PageQuestion question, CancellationToken cancellation)
    {
        var answer = new PageAnswer();
        using CancellationTokenRegistration registration = cancellation.Register(() => answer.Give(null));
        Tell(() => tab.Ask(question, answer.Give), () => answer.Give(null));
        return answer.Wait();
    }

    public void Log(string text) => context.Host.Log(text);

    /// <summary>A page that is no longer there has nothing to say.</summary>
    private void Tell(Action action, Action? otherwise = null) => _ui.Post(
        _ =>
        {
            if (tab.IsShowing(page))
            {
                action();
            }
            else
            {
                otherwise?.Invoke();
            }
        },
        null);

    /// <summary>Lets a script wait for its reader.</summary>
    private sealed class PageAnswer
    {
        private readonly object _lock = new();
        private bool _isGiven;
        private string? _text;

        public void Give(string? text)
        {
            lock (_lock)
            {
                if (!_isGiven)
                {
                    (_isGiven, _text) = (true, text);
                    global::System.Threading.Monitor.PulseAll(_lock);
                }
            }
        }

        public string? Wait()
        {
            lock (_lock)
            {
                while (!_isGiven)
                {
                    global::System.Threading.Monitor.Wait(_lock);
                }

                return _text;
            }
        }
    }
}
