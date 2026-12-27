using System.Globalization;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Applications.Web;

/// <summary>
/// The cookies of each user that outlive the session, in <c>~/.cookies</c>. Whoever has one may be somebody on a web site,
/// so the time machine keeps no copies of the file.
/// </summary>
public sealed class CookieList(FileService files) : UserList<WebCookie>(files, ".cookies")
{
    protected override IEnumerable<string> Format(WebCookie item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return
        [
            item.Domain, item.Path, (item.Expires?.ToUnixTimeSeconds() ?? 0).ToString(CultureInfo.InvariantCulture), item.Reach.ToString(),
            $"{(item.IsForAllServers ? "a" : "")}{(item.IsSecure ? "s" : "")}{(item.IsHidden ? "h" : "")}-", item.Name, item.Value,
        ];
    }

    protected override WebCookie? Parse(string[] fields) =>
        fields is [{ Length: > 0 } domain, ['/', ..] path, var time, var reach, var flags, var name, var value]
            && long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) && seconds is > 0 and < 100_000_000_000
            && Enum.TryParse(reach, out WebCookieReach known) && Enum.IsDefined(known)
            ? new WebCookie(name, value, domain)
            {
                Path = path,
                Expires = DateTimeOffset.FromUnixTimeSeconds(seconds),
                Reach = known,
                IsForAllServers = flags.Contains('a', StringComparison.Ordinal),
                IsSecure = flags.Contains('s', StringComparison.Ordinal),
                IsHidden = flags.Contains('h', StringComparison.Ordinal),
            }
            : null;
}
