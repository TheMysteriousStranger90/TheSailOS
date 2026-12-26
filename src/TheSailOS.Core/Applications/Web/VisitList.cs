using System.Globalization;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Applications.Web;

/// <summary>The pages each user has seen, in <c>~/.visits</c>, the newest first. Each page is there once.</summary>
public sealed class VisitList(FileService files, TimeProvider clock) : UserList<PageVisit>(files, ".visits")
{
    private const int MaximumVisits = 300;

    public void Add(ShellSession session, string title, Uri address) =>
        Change(session, all => all.Where(visit => visit.Address != address).Prepend(new PageVisit(clock.GetUtcNow(), title, address)).Take(MaximumVisits));

    public void Clear(ShellSession session) => Change(session, static _ => []);

    protected override IEnumerable<string> Format(PageVisit item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return [item.Time.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), item.Address.AbsoluteUri, OneLine(item.Title)];
    }

    protected override PageVisit? Parse(string[] fields) =>
        fields is [var time, var address, var title]
            && long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) && seconds < 100_000_000_000
            && WebAddress.TryParse(address, out Uri? parsed)
            ? new PageVisit(DateTimeOffset.FromUnixTimeSeconds(seconds), title, parsed)
            : null;
}
