using System.Globalization;

namespace TheSailOS.Core.Network.Web;

/// <summary>
/// The cookies of one user. Only the site that is open is told and may set them: what a page loads from elsewhere, such as
/// advertisements that want to recognize their readers everywhere, gets none. Several threads use it.
/// </summary>
public sealed class CookieJar(TimeProvider clock)
{
    private const int MaximumPerSite = 60;
    private const int MaximumCookies = 1500;
    private const int MaximumLength = 4096;

    /// <summary>What is wanted longer than this ends then.</summary>
    private static readonly TimeSpan s_longest = TimeSpan.FromDays(400);

    private readonly Lock _lock = new();
    private readonly List<WebCookie> _cookies = [];

    /// <summary>Goes up with each change.</summary>
    public int Version { get; private set; }

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _cookies.Count;
            }
        }
    }

    /// <summary>Those that are kept when the browser is closed.</summary>
    public IReadOnlyList<WebCookie> GetLasting()
    {
        lock (_lock)
        {
            DropOld();
            return [.. _cookies.Where(static cookie => cookie.Expires is not null)];
        }
    }

    /// <summary>Brings back what was kept.</summary>
    public void Restore(IEnumerable<WebCookie> cookies)
    {
        lock (_lock)
        {
            _cookies.InsertRange(0, cookies.Where(kept => !_cookies.Exists(known => IsSame(known, kept))).Take(MaximumCookies));
            DropOld();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _cookies.Clear();
            Version++;
        }
    }

    /// <summary>What a server is told.</summary>
    /// <param name="address">What is asked for.</param>
    /// <param name="site">The page it is asked from, or <see langword="null"/> if the reader has typed the address.</param>
    /// <param name="isPage">Whether it is a page that will be shown, and not a part of one.</param>
    /// <param name="isSending">Whether a form is sent.</param>
    /// <returns><c>name=value; other=value</c>, or an empty text.</returns>
    public string GetHeader(Uri address, Uri? site, bool isPage, bool isSending) =>
        Join(Find(address, site is null || WebSite.AreTogether(site, address) ? WebCookieReach.Strict
            : !isPage ? null
            : isSending ? WebCookieReach.None
            : WebCookieReach.Lax));

    /// <summary>What the scripts of a page may see.</summary>
    public string GetVisible(Uri page) => Join(Find(page, WebCookieReach.Strict).Where(static cookie => !cookie.IsHidden));

    /// <summary>A server, or a script on its page, sets one.</summary>
    /// <param name="address">Who sets it.</param>
    /// <param name="site">The page that is open, or <see langword="null"/> if this will be it.</param>
    /// <param name="text">Such as <c>name=value; Path=/; Secure</c>.</param>
    /// <param name="isScript">Whether a script does it. Scripts cannot touch hidden ones.</param>
    public void Set(Uri address, Uri? site, string text, bool isScript = false)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(text);

        if ((site is not null && !WebSite.AreTogether(site, address)) || Parse(address, text) is not { } cookie || (isScript && cookie.IsHidden))
        {
            return;
        }

        lock (_lock)
        {
            int known = _cookies.FindIndex(other => IsSame(other, cookie));
            if (known >= 0)
            {
                if (isScript && _cookies[known].IsHidden)
                {
                    return;
                }

                // What is not encrypted must not replace what is.
                if (_cookies[known].IsSecure && !WebAddress.IsSecure(address))
                {
                    return;
                }

                _cookies.RemoveAt(known);
            }

            Version++;
            if (cookie.Expires <= clock.GetUtcNow())
            {
                return;
            }

            _cookies.Add(cookie);
            string name = WebSite.GetName(cookie.Domain);
            WebCookie[] together = [.. _cookies.Where(other => WebSite.GetName(other.Domain) == name)];
            if (together.Length > MaximumPerSite)
            {
                _cookies.Remove(together[0]);
            }

            if (_cookies.Count > MaximumCookies)
            {
                _cookies.RemoveAt(0);
            }
        }
    }

    private static bool IsSame(WebCookie first, WebCookie second) => first.Name == second.Name && first.Domain == second.Domain && first.Path == second.Path;

    private static string Join(IEnumerable<WebCookie> cookies) => string.Join("; ", cookies.Select(static cookie => cookie.Name.Length > 0 ? $"{cookie.Name}={cookie.Value}" : cookie.Value));

    private static bool IsBelow(string path, string parent) =>
        path.StartsWith(parent, StringComparison.Ordinal) && (parent.EndsWith('/') || path.Length == parent.Length || path[parent.Length] == '/');

    /// <param name="address">What is asked for.</param>
    /// <param name="reach">How far a cookie must reach to be told, or <see langword="null"/> for none at all.</param>
    private List<WebCookie> Find(Uri address, WebCookieReach? reach)
    {
        ArgumentNullException.ThrowIfNull(address);
        if (reach is null)
        {
            return [];
        }

        string host = address.IdnHost;
        lock (_lock)
        {
            DropOld();

            // The more exact path comes first; that is what servers expect.
            return [.. _cookies.Where(cookie =>
                    cookie.Reach >= reach
                    && (!cookie.IsSecure || WebAddress.IsSecure(address))
                    && (host.Equals(cookie.Domain, StringComparison.OrdinalIgnoreCase) || (cookie.IsForAllServers && host.EndsWith("." + cookie.Domain, StringComparison.OrdinalIgnoreCase)))
                    && IsBelow(address.AbsolutePath, cookie.Path))
                .OrderByDescending(static cookie => cookie.Path.Length)];
        }
    }

    private WebCookie? Parse(Uri address, string text)
    {
        if (text.Length > MaximumLength || text.Any(char.IsControl))
        {
            return null;
        }

        string[] parts = text.Split(';');
        int equals = parts[0].IndexOf('=', StringComparison.Ordinal);
        string name = equals < 0 ? "" : parts[0][..equals].Trim();
        var cookie = new WebCookie(name, parts[0][(equals + 1)..].Trim(), address.IdnHost) { Path = GetFolder(address) };
        if (cookie.Name.Length + cookie.Value.Length == 0)
        {
            return null;
        }

        bool hasAge = false;
        DateTimeOffset now = clock.GetUtcNow();
        foreach (string part in parts.Skip(1))
        {
            int mark = part.IndexOf('=', StringComparison.Ordinal);
            string value = mark < 0 ? "" : part[(mark + 1)..].Trim();
            switch ((mark < 0 ? part : part[..mark]).Trim().ToUpperInvariant())
            {
                case "SECURE":
                    cookie = cookie with { IsSecure = true };
                    break;
                case "HTTPONLY":
                    cookie = cookie with { IsHidden = true };
                    break;
                case "PATH" when value.StartsWith('/'):
                    cookie = cookie with { Path = value };
                    break;
                case "DOMAIN" when value.Trim('.') is { Length: > 0 } domain && !domain.Equals(address.IdnHost, StringComparison.OrdinalIgnoreCase):
                    if (!address.IdnHost.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase) || WebSite.IsShared(domain) || global::System.Net.IPAddress.TryParse(address.IdnHost, out _))
                    {
                        return null;
                    }

                    cookie = cookie with { Domain = domain, IsForAllServers = true };
                    break;
                case "DOMAIN" when value.Length > 0:
                    cookie = cookie with { IsForAllServers = !WebSite.IsShared(address.IdnHost) };
                    break;
                case "MAX-AGE" when long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long seconds):
                    hasAge = true;
                    cookie = cookie with { Expires = now + TimeSpan.FromSeconds(Math.Clamp(seconds, 0, (long)s_longest.TotalSeconds)) };
                    break;
                case "EXPIRES" when !hasAge && ParseTime(value) is { } time:
                    cookie = cookie with { Expires = time < now + s_longest ? time : now + s_longest };
                    break;
                case "SAMESITE":
                    cookie = cookie with
                    {
                        Reach = value.Equals("strict", StringComparison.OrdinalIgnoreCase) ? WebCookieReach.Strict
                            : value.Equals("none", StringComparison.OrdinalIgnoreCase) ? WebCookieReach.None
                            : WebCookieReach.Lax,
                    };
                    break;
            }
        }

        bool isPromised = (!cookie.Name.StartsWith("__Secure-", StringComparison.OrdinalIgnoreCase) || cookie.IsSecure)
            && (!cookie.Name.StartsWith("__Host-", StringComparison.OrdinalIgnoreCase) || cookie is { IsSecure: true, IsForAllServers: false, Path: "/" });
        return isPromised && (!cookie.IsSecure || WebAddress.IsSecure(address)) && (cookie.Reach != WebCookieReach.None || cookie.IsSecure) ? cookie : null;
    }

    /// <summary>Such as <c>Wed, 21 Oct 2026 07:28:00 GMT</c>, or with a line between the parts of the date.</summary>
    private static DateTimeOffset? ParseTime(string text)
    {
        string[] formats = ["ddd, d MMM yyyy H:mm:ss", "ddd, d MMM yy H:mm:ss", "dddd, d MMM yy H:mm:ss", "ddd MMM d H:mm:ss yyyy"];
        string clean = text.Replace('-', ' ').Replace("GMT", "", StringComparison.OrdinalIgnoreCase).Replace("UTC", "", StringComparison.OrdinalIgnoreCase).Trim();
        return DateTimeOffset.TryParseExact(clean, formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out DateTimeOffset time) ? time : null;
    }

    private static string GetFolder(Uri address)
    {
        string path = address.AbsolutePath;
        int last = path.LastIndexOf('/');
        return last <= 0 ? "/" : path[..last];
    }

    private void DropOld()
    {
        DateTimeOffset now = clock.GetUtcNow();
        _cookies.RemoveAll(cookie => cookie.Expires <= now);
    }
}
