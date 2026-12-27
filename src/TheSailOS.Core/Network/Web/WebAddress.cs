using System.Diagnostics.CodeAnalysis;

namespace TheSailOS.Core.Network.Web;

/// <summary>Addresses as people type them and as pages contain them.</summary>
public static class WebAddress
{
    private const int MaximumLength = 4000;

    /// <summary>Understands <c>example.com</c> too, and then takes the secure way.</summary>
    public static bool TryParse(string text, [NotNullWhen(true)] out Uri? address)
    {
        ArgumentNullException.ThrowIfNull(text);

        address = null;
        string trimmed = text.Trim();
        if (trimmed.Length is 0 or > MaximumLength || trimmed.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (!trimmed.Contains("://", StringComparison.Ordinal))
        {
            // Without a dot it is a word, not a server. A port or a path says that it is meant as an address.
            int end = trimmed.AsSpan().IndexOfAny('/', '?', '#');
            string server = end < 0 ? trimmed : trimmed[..end];
            if (!server.Contains('.', StringComparison.Ordinal) && !server.StartsWith("localhost", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            trimmed = "https://" + trimmed;
        }

        address = Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? parsed) && IsWeb(parsed) ? parsed : null;
        return address is not null;
    }

    /// <summary>What a link on a page means.</summary>
    public static bool TryResolve(Uri page, string link, [NotNullWhen(true)] out Uri? address)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(link);

        address = link.Length <= MaximumLength && Uri.TryCreate(page, link.Trim(), out Uri? parsed) && IsWeb(parsed) ? parsed : null;
        return address is not null;
    }

    /// <summary>
    /// Only what this system can load. An address with a user name in it is refused: it is mostly there to make
    /// <c>https://bank.com@evil.com</c> look like the bank.
    /// </summary>
    public static bool IsWeb([NotNullWhen(true)] Uri? address) =>
        address is { IsAbsoluteUri: true, UserInfo.Length: 0, Host.Length: > 0 } && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);

    public static bool IsSecure(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.Scheme == Uri.UriSchemeHttps;
    }

    /// <summary>The address without the place on the page.</summary>
    public static Uri WithoutFragment(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.Fragment.Length == 0 ? address : new Uri(address.GetLeftPart(UriPartial.Query));
    }

    /// <summary>A name for a file with the contents of an address. It never contains a directory.</summary>
    public static string GetFileName(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        string path = Uri.UnescapeDataString(address.AbsolutePath);
        string name = CleanFileName(path[(path.LastIndexOf('/') + 1)..]);
        return name.Length > 0 ? name : CleanFileName(address.Host) + ".html";
    }

    /// <summary>Leaves out what no name of a file may contain.</summary>
    public static string CleanFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        const int MaximumNameLength = 80;
        string clean = string.Concat(name.Select(static character =>
            char.IsControl(character) || character is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '_' : character)).Trim(' ', '.');
        if (clean.Length <= MaximumNameLength)
        {
            return clean;
        }

        string extension = Path.GetExtension(clean);
        return extension.Length < 10 ? clean[..(MaximumNameLength - extension.Length)] + extension : clean[..MaximumNameLength];
    }
}
