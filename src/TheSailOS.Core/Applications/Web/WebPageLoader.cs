using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web;

/// <summary>Loads pages with what belongs to them.</summary>
public static class WebPageLoader
{
    private const int MaximumPageLength = 6 * 1024 * 1024;
    private const int MaximumSheetLength = 1024 * 1024;
    private const int MaximumScriptLength = 2 * 1024 * 1024;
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
    public static (WebPage? Page, Uri? File) Load(Uri address, string languages, CancellationToken cancellation) =>
        Load(new WebQuery(address) { Languages = languages }, keepsScripts: false, cancellation);

    /// <param name="query">Which page, and with it a form, the cookies, and the page before.</param>
    /// <param name="keepsScripts">Whether its scripts will run.</param>
    /// <param name="cancellation">The reader does not want it any more.</param>
    public static (WebPage? Page, Uri? File) Load(WebQuery query, bool keepsScripts, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(query);
        query = query with { IsPage = true, Accept = "text/html,text/plain,image/png,image/jpeg;q=0.9,*/*;q=0.5", MayBePacked = true, MayBecomeInsecure = true, TakesErrors = query.Body is not null };

        for (int i = 0; ; i++)
        {
            string contentType;
            byte[] contents;
            Uri source;
            bool isLocal;
            using (WebAnswer answer = WebLoader.Open(query, cancellation))
            {
                contentType = answer.ContentType;
                source = answer.Address;
                isLocal = answer.IsLocal;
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

            WebPage page = WebPage.Parse(source, PageText.Decode(contents, contentType), keepsScripts);
            page.IsLocal = isLocal;
            if (i < MaximumForwards && page.Forward is { } forward && WebAddress.TryResolve(page.BaseAddress, forward, out Uri? next) && next != source)
            {
                query = query with { Address = next, Body = null, Site = source };
                continue;
            }

            LoadSheets(page, query.Cookies, cancellation);
            return (page, null);
        }
    }

    /// <summary>Loads a picture of a page.</summary>
    /// <param name="page">The page.</param>
    /// <param name="source">What the page calls it.</param>
    /// <param name="cancellation">The reader has left the page.</param>
    /// <param name="cookies">The cookies of the reader, or <see langword="null"/>.</param>
    /// <returns>The file, or <see langword="null"/> if there is none that can be shown.</returns>
    public static byte[]? LoadPicture(WebPage page, string source, CancellationToken cancellation, CookieJar? cookies = null)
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
            using WebAnswer answer = WebLoader.Open(new WebQuery(address) { Accept = "image/png,image/jpeg", Cookies = cookies, Site = page.Address, RefusesLocal = !page.IsLocal }, cancellation);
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

    /// <summary>Loads a script of a page.</summary>
    /// <returns>Its text, or <see langword="null"/> if there is none.</returns>
    public static string? LoadScript(WebPage page, string source, CookieJar? cookies, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(source);
        if (!WebAddress.TryResolve(page.BaseAddress, source, out Uri? address) || IsMixed(page, address))
        {
            return null;
        }

        try
        {
            using WebAnswer answer = WebLoader.Open(new WebQuery(address) { MayBePacked = true, Cookies = cookies, Site = page.Address, RefusesLocal = !page.IsLocal }, cancellation);

            // Some servers answer with a page that says "not found".
            return answer.ContentType.Contains("html", StringComparison.OrdinalIgnoreCase) ? null : PageText.Decode(answer.ReadAll(MaximumScriptLength, cancellation), answer.ContentType);
        }
        catch (WebFailedException)
        {
            return null;
        }
    }

    /// <summary>Loads the style sheets that are not here yet.</summary>
    /// <returns>Whether there were any.</returns>
    public static bool LoadSheets(WebPage page, CookieJar? cookies, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(page);
        string[] wanted;
        lock (page.SyncRoot)
        {
            wanted = [.. page.SheetLinks.Take(MaximumSheets).Where(link => !page.KnowsSheet(link))];
        }

        long end = Environment.TickCount64 + SheetMilliseconds;
        foreach (string link in wanted)
        {
            cancellation.ThrowIfCancellationRequested();
            string text = "";
            if (Environment.TickCount64 > end)
            {
                break;
            }

            if (!WebAddress.TryResolve(page.BaseAddress, link, out Uri? address) || IsMixed(page, address))
            {
                Keep();
                continue;
            }

            try
            {
                using WebAnswer answer = WebLoader.Open(new WebQuery(address) { Accept = "text/css", MayBePacked = true, Cookies = cookies, Site = page.Address, RefusesLocal = !page.IsLocal }, cancellation);
                text = PageText.Decode(answer.ReadAll(MaximumSheetLength, cancellation), answer.ContentType);
            }
            catch (WebFailedException)
            {
                // The page looks simpler without it, but it can be read.
            }

            Keep();

            void Keep()
            {
                lock (page.SyncRoot)
                {
                    page.AddSheet(link, text);
                }
            }
        }

        return wanted.Length > 0;
    }

    private enum PageKind
    {
        Page,
        Text,
        Picture,
        File,
    }
}
