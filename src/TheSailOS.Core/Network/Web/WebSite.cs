using System.Collections.Frozen;
using System.Net;

namespace TheSailOS.Core.Network.Web;

/// <summary>Which servers belong together, such as <c>www.example.com</c> and <c>shop.example.com</c>.</summary>
public static class WebSite
{
    /// <summary>
    /// Domains where strangers get names below. The real list has ten thousand entries. If one is missing, two strangers there
    /// could read the cookies they set for the whole domain, but never those that a server keeps for itself.
    /// </summary>
    private static readonly FrozenSet<string> s_shared = FrozenSet.ToFrozenSet(
    [
        "github.io", "gitlab.io", "pages.dev", "workers.dev", "vercel.app", "netlify.app", "web.app", "firebaseapp.com", "herokuapp.com", "azurewebsites.net",
        "blogspot.com", "cloudfront.net", "amazonaws.com", "fly.dev", "onrender.com", "surge.sh", "glitch.me", "repl.co", "ngrok.io", "ngrok.app", "myshopify.com", "wordpress.com",
        "tumblr.com", "weebly.com", "neocities.org", "readthedocs.io", "appspot.com", "deno.dev", "render.com", "streamlit.app", "hf.space", "duckdns.org",
    ], StringComparer.OrdinalIgnoreCase);

    /// <summary>The part of a name that somebody has registered: <c>example.co.uk</c> for <c>www.example.co.uk</c>.</summary>
    public static string GetName(string host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string[] parts = host.Split('.');
        if (parts.Length <= 2 || IPAddress.TryParse(host, out _))
        {
            return host;
        }

        int count = 2;
        while (count < parts.Length && IsShared(string.Join('.', parts[^count..])))
        {
            count++;
        }

        return string.Join('.', parts[^count..]);
    }

    public static bool AreTogether(Uri first, Uri second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        // A page without encryption may have been written by anybody on the way.
        return first.Scheme == second.Scheme && GetName(first.IdnHost).Equals(GetName(second.IdnHost), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether two addresses have the same server, port and encryption. Only then a page may read the other one.</summary>
    public static bool AreSame(Uri first, Uri second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return first.Scheme == second.Scheme && first.Port == second.Port && first.IdnHost.Equals(second.IdnHost, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether an address belongs to this house and not to the internet.</summary>
    internal static bool IsLocal(IPAddress address) =>
        address.GetAddressBytes() is not [var first, var second, _, _]
        || first is 0 or 10 or 127
        || (first == 172 && second is >= 16 and < 32)
        || (first == 192 && second == 168)
        || (first == 169 && second == 254)
        || (first == 100 && second is >= 64 and < 128);

    /// <summary>Whether nobody owns a domain alone, such as <c>com</c> or <c>co.uk</c>.</summary>
    internal static bool IsShared(string domain)
    {
        string[] parts = domain.Split('.');

        // Two short parts of which the last is a country: co.uk, com.ua, org.au, ne.jp.
        return parts.Length == 1 || s_shared.Contains(domain) || (parts is [{ Length: <= 3 }, { Length: 2 }] && parts[0] is "co" or "com" or "net" or "org" or "gov" or "edu" or "ac" or "or" or "ne" or "go" or "gob" or "mil" or "in" or "me" or "ltd" or "plc");
    }
}
