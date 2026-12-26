using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web;

/// <summary>Loads pages with what belongs to them.</summary>
public static class WebPageLoader
{
    private const int MaximumPageLength = 6 * 1024 * 1024;
    private const int MaximumSheetLength = 1024 * 1024;
    private const int MaximumPictureLength = 8 * 1024 * 1024;
    private const int MaximumSheets = 12;
    private const int MaximumForwards = 3;

    /// <summary>Whoever waits for a text does not want to wait longer for its look.</summary>
    private const long SheetMilliseconds = 10_000;

    /// <summary>Takes seconds; not for a thread that draws.</summary>
    /// <param name="address">Where the page is.</param>
    /// <param name="languages">The languages of the reader.</param>
    /// <param name="cancellation">The reader does not want it any more.</param>
    /// <returns>The page, or where a file is that no page can show and that should be downloaded.</returns>
    /// <exception cref="WebFailedException">It could not be loaded.</exception>
    public static (WebPage? Page, Uri? File) Load(Uri address, string languages, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(address);

        for (int i = 0; ; i++)
        {
            string contentType;
            byte[] contents;
            Uri source;
            using (WebAnswer answer = WebLoader.Open(
                new WebQuery(address) { Accept = "text/html,text/plain,image/png,image/jpeg;q=0.9,*/*;q=0.5", Languages = languages, MayBePacked = true, MayBecomeInsecure = true }, cancellation))
            {
                contentType = answer.ContentType;
                source = answer.Address;
                PageKind kind = GetKind(contentType, answer.GetHeader("Content-Disposition"), source);
                if (kind == PageKind.File)
                {
                    return (null, source);
                }

                if (kind == PageKind.Picture)
                {
                    return (WebPage.FromPicture(source), null);
                }

                contents = answer.ReadAll(MaximumPageLength, cancellation);
                if (kind == PageKind.Text)
                {
                    return (WebPage.FromText(source, PageText.Decode(contents, contentType)), null);
                }
            }

            WebPage page = WebPage.Parse(source, PageText.Decode(contents, contentType));
            if (i < MaximumForwards && page.Forward is { } forward && WebAddress.TryResolve(page.BaseAddress, forward, out Uri? next) && next != source)
            {
                address = next;
                continue;
            }

            LoadSheets(page, cancellation);
            return (page, null);
        }
    }

    /// <summary>Loads a picture of a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="source">What the page calls it.</param>
    /// <param name="cancellation">The reader has left the page.</param>
    /// <returns>The file, or <see langword="null"/> if there is none that can be shown.</returns>
    public static byte[]? LoadPicture(WebPage page, string source, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);

        byte[] contents;
        if (source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
        {
            int comma = source.IndexOf(',', StringComparison.Ordinal);
            byte[] buffer = new byte[source.Length];
            if (comma < 0 || !source[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase) || !Convert.TryFromBase64String(source[(comma + 1)..], buffer, out int length))
            {
                return null;
            }

            contents = buffer[..length];
        }
        else if (WebAddress.TryResolve(page.BaseAddress, source, out Uri? address) && !IsMixed(page, address))
        {
            using WebAnswer answer = WebLoader.Open(new WebQuery(address) { Accept = "image/png,image/jpeg" }, cancellation);
            contents = answer.ReadAll(MaximumPictureLength, cancellation);
        }
        else
        {
            return null;
        }

        return PictureSize.Read(contents) is null ? null : contents;
    }

    private static PageKind GetKind(string contentType, string disposition, Uri address)
    {
        string type = contentType.Split(';')[0].Trim();
        return disposition.StartsWith("attachment", StringComparison.OrdinalIgnoreCase) ? PageKind.File
            : type.Equals("image/png", StringComparison.OrdinalIgnoreCase) || type.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) ? PageKind.Picture
            : type.Equals("text/html", StringComparison.OrdinalIgnoreCase) || type.Equals("application/xhtml+xml", StringComparison.OrdinalIgnoreCase) ? PageKind.Page
            : type.StartsWith("text/", StringComparison.OrdinalIgnoreCase) || type.EndsWith("json", StringComparison.OrdinalIgnoreCase) || type.EndsWith("xml", StringComparison.OrdinalIgnoreCase) ? PageKind.Text
            : type.Length == 0 && Path.GetExtension(address.AbsolutePath) is "" or ".html" or ".htm" ? PageKind.Page
            : PageKind.File;
    }

    /// <summary>Whether a part without encryption would come into a secure page.</summary>
    private static bool IsMixed(WebPage page, Uri part) => WebAddress.IsSecure(page.Address) && !WebAddress.IsSecure(part);

    private static void LoadSheets(WebPage page, CancellationToken cancellation)
    {
        long end = Environment.TickCount64 + SheetMilliseconds;
        foreach (string link in page.SheetLinks.Take(MaximumSheets))
        {
            cancellation.ThrowIfCancellationRequested();
            if (Environment.TickCount64 > end)
            {
                return;
            }

            if (!WebAddress.TryResolve(page.BaseAddress, link, out Uri? address) || IsMixed(page, address))
            {
                continue;
            }

            try
            {
                using WebAnswer answer = WebLoader.Open(new WebQuery(address) { Accept = "text/css", MayBePacked = true }, cancellation);
                page.AddSheet(PageText.Decode(answer.ReadAll(MaximumSheetLength, cancellation), answer.ContentType));
            }
            catch (WebFailedException)
            {
                // The page looks simpler without it, but it can be read.
            }
        }
    }

    private enum PageKind
    {
        Page,
        Text,
        Picture,
        File,
    }
}
