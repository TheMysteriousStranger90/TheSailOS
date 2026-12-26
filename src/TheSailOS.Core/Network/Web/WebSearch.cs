namespace TheSailOS.Core.Network.Web;

/// <summary>Finds pages with DuckDuckGo, which has a version without JavaScript and keeps no profiles.</summary>
public static class WebSearch
{
    private const string Host = "duckduckgo.com";

    public static Uri GetAddress(string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return new Uri($"https://html.{Host}/html/?q={Uri.EscapeDataString(words.Trim())}");
    }

    /// <summary>The results lead over a page that counts clicks. This goes to the real one at once.</summary>
    public static Uri Unwrap(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        const string Mark = "uddg=";
        if (address.AbsolutePath != "/l/" || !(address.Host == Host || address.Host.EndsWith("." + Host, StringComparison.Ordinal)))
        {
            return address;
        }

        string? target = address.Query.TrimStart('?').Split('&')
            .Where(static part => part.StartsWith(Mark, StringComparison.Ordinal)).Select(static part => part[Mark.Length..]).FirstOrDefault();
        return target is not null && WebAddress.TryParse(Uri.UnescapeDataString(target), out Uri? real) ? real : address;
    }
}
