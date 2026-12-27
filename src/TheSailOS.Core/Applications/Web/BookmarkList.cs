using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Planning;
using TheSailOS.Core.Storage;

namespace TheSailOS.Core.Applications.Web;

/// <summary>The bookmarks of each user, in <c>~/.bookmarks</c>.</summary>
public sealed class BookmarkList(FileService files) : UserList<Bookmark>(files, ".bookmarks")
{
    protected override IEnumerable<string> Format(Bookmark item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return [item.Address.AbsoluteUri, OneLine(item.Title)];
    }

    protected override Bookmark? Parse(string[] fields) =>
        fields is [var address, var title] && WebAddress.TryParse(address, out Uri? parsed) ? new Bookmark(title.Length > 0 ? title : parsed.Host, parsed) : null;
}
