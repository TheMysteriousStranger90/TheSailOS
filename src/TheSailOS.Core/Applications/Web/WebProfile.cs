using TheSailOS.Core.Applications.Web.Scripts;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Shell;

namespace TheSailOS.Core.Applications.Web;

/// <summary>What web sites remember about a user who is logged in: the same for all windows of the browser.</summary>
public sealed class WebProfile(CookieList list, ShellSession session, TimeProvider clock)
{
    private readonly Lock _lock = new();
    private bool _isLoaded;
    private int _saved;

    public CookieJar Cookies { get; } = new(clock);

    public PageStorage Storage { get; } = new();

    /// <summary>Reads the cookies from the disk, the first time.</summary>
    public void Load()
    {
        lock (_lock)
        {
            if (!_isLoaded)
            {
                Cookies.Restore(list.Load(session));
                _isLoaded = true;
                _saved = Cookies.Version;
            }
        }
    }

    /// <summary>Writes the cookies to the disk if there are other ones.</summary>
    /// <param name="keeps">Whether the user wants to keep them. Otherwise the file is emptied.</param>
    public void Save(bool keeps)
    {
        lock (_lock)
        {
            int version = Cookies.Version;
            if (!_isLoaded || version == _saved)
            {
                return;
            }

            IReadOnlyList<WebCookie> lasting = keeps ? Cookies.GetLasting() : [];
            if (lasting.Count > 0 || list.Load(session).Count > 0)
            {
                list.Change(session, _ => lasting);
            }

            _saved = version;
        }
    }

    /// <summary>Forgets everything. Whoever was signed in on a site is a stranger there.</summary>
    public void Clear()
    {
        Cookies.Clear();
        Storage.Clear();
        Save(keeps: false);
    }
}
