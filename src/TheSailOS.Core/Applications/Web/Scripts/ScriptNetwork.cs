using System.Collections.Frozen;
using System.Text;
using TheSailOS.Core.Network.Web;

namespace TheSailOS.Core.Applications.Web.Scripts;

/// <summary>
/// What scripts may load. The rules of the web protect the reader from the page: it can read the answers of its own server,
/// those of others only if they allow it, and nothing in the local network unless it comes from there itself.
/// </summary>
internal sealed class ScriptNetwork(PageRuntime runtime)
{
    private const int MaximumLength = 4 * 1024 * 1024;

    /// <summary>These belong to the browser.</summary>
    private static readonly FrozenSet<string> s_ownHeaders = FrozenSet.ToFrozenSet(
    [
        "accept-charset", "accept-encoding", "access-control-request-headers", "access-control-request-method", "connection", "content-length", "cookie", "cookie2", "date", "dnt",
        "expect", "host", "keep-alive", "origin", "range", "referer", "set-cookie", "te", "trailer", "transfer-encoding", "upgrade", "user-agent", "via", "content-type",
    ], StringComparer.OrdinalIgnoreCase);

    private static readonly string[] s_typeHeader = ["CONTENT-TYPE"];

    private static readonly FrozenSet<string> s_simpleHeaders = FrozenSet.ToFrozenSet(["accept", "accept-language", "content-language"], StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> s_visibleHeaders =
        FrozenSet.ToFrozenSet(["cache-control", "content-language", "content-length", "content-type", "expires", "last-modified", "pragma"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Asks a server and waits.</summary>
    /// <param name="question">What the script wants.</param>
    /// <returns>The answer, or one with the status 0 and the reason.</returns>
    public ScriptAnswer Load(ScriptQuestion question)
    {
        try
        {
            return LoadOrThrow(question);
        }
        catch (WebFailedException exception)
        {
            return ScriptAnswer.Failed(exception.Failure.ToString());
        }
        catch (InvalidDataException)
        {
            return ScriptAnswer.Failed("Broken");
        }
    }

    private static bool IsWord(string text) => text.Length is > 0 and < 100 && text.All(static letter => char.IsAsciiLetterOrDigit(letter) || "!#$%&'*+-.^_`|~".Contains(letter, StringComparison.Ordinal));

    private static bool Names(string list, string wanted) =>
        list.Split(',').Any(name => name.Trim() is var each && (each == "*" || each.Equals(wanted, StringComparison.OrdinalIgnoreCase)));

    private ScriptAnswer LoadOrThrow(ScriptQuestion question)
    {
        Uri page = runtime.Page.Address;
        if (!Uri.TryCreate(question.Address, UriKind.Absolute, out Uri? address) || !WebAddress.IsWeb(address))
        {
            return ScriptAnswer.Failed("This address cannot be loaded");
        }

        if (WebAddress.IsSecure(page) && !WebAddress.IsSecure(address))
        {
            return ScriptAnswer.Failed("A secure page must not load something without encryption");
        }

        string method = question.Method.ToUpperInvariant();
        if (!IsWord(method) || method is "CONNECT" or "TRACE" or "TRACK")
        {
            return ScriptAnswer.Failed("This method is not allowed");
        }

        string type = question.Headers.LastOrDefault(static header => header.Key.Equals("content-type", StringComparison.OrdinalIgnoreCase)).Value ?? "text/plain;charset=UTF-8";
        KeyValuePair<string, string>[] headers =
        [
            .. question.Headers.Where(static header => IsWord(header.Key) && !s_ownHeaders.Contains(header.Key) && !header.Value.Any(char.IsControl)
                && !header.Key.StartsWith("sec-", StringComparison.OrdinalIgnoreCase) && !header.Key.StartsWith("proxy-", StringComparison.OrdinalIgnoreCase)),
        ];
        bool isOwn = WebSite.AreSame(page, address);
        bool isSimple = method is "GET" or "HEAD" or "POST" && headers.All(static header => s_simpleHeaders.Contains(header.Key))
            && (question.Body is null || type.Split(';')[0].Trim().ToUpperInvariant() is "TEXT/PLAIN" or "APPLICATION/X-WWW-FORM-URLENCODED" or "MULTIPART/FORM-DATA");
        var query = new WebQuery(address)
        {
            Method = method,
            Headers = headers,
            Body = question.Body is null || method is "GET" or "HEAD" ? null : Encoding.UTF8.GetBytes(question.Body),
            BodyType = type,
            Languages = runtime.Services.Languages,
            MayBePacked = true,
            Cookies = question.HasCookies ? runtime.Services.Cookies : null,
            Site = page,
            TellsOrigin = !isOwn || method is not ("GET" or "HEAD"),
            RefusesLocal = !runtime.Page.IsLocal,
            TakesErrors = true,
            StaysOnServer = !isSimple,
        };
        if (!isOwn && !isSimple && !IsPermitted(query, method, [.. headers.Select(static header => header.Key.ToUpperInvariant()), .. question.Body is null ? Enumerable.Empty<string>() : s_typeHeader]))
        {
            return ScriptAnswer.Failed("The server does not allow this");
        }

        using WebAnswer answer = WebLoader.Open(query, runtime.Closing);
        bool mayRead = isOwn && WebSite.AreSame(page, answer.Address);
        if (!mayRead && !Allows(answer, page))
        {
            return ScriptAnswer.Failed("The server does not let this page read the answer");
        }

        string exposed = answer.GetHeader("Access-Control-Expose-Headers");
        string text = PageText.Decode(answer.ReadAll(MaximumLength, runtime.Closing), answer.ContentType.Contains("charset", StringComparison.OrdinalIgnoreCase) ? answer.ContentType : "text/plain; charset=utf-8");
        return new ScriptAnswer(answer.Status, answer.Reason, answer.Address.AbsoluteUri, text)
        {
            Headers = [.. answer.Headers.Where(header => mayRead || s_visibleHeaders.Contains(header.Key) || Names(exposed, header.Key))],
        };
    }

    private static bool Allows(WebAnswer answer, Uri page) =>
        answer.GetHeader("Access-Control-Allow-Origin").Trim() is var allowed && (allowed == "*" || allowed.Equals(page.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase));

    /// <summary>Asks another server whether it wants to be asked such a thing at all.</summary>
    private bool IsPermitted(WebQuery query, string method, string[] headers)
    {
        using WebAnswer answer = WebLoader.Open(
            query with
            {
                Method = "OPTIONS",
                Body = null,
                Cookies = null,
                Headers =
                [
                    KeyValuePair.Create("Access-Control-Request-Method", method),
                    .. headers.Length == 0 ? [] : new[] { KeyValuePair.Create("Access-Control-Request-Headers", string.Join(", ", headers.Order(StringComparer.Ordinal))) },
                ],
            },
            runtime.Closing);
        return answer.Status is >= 200 and < 300 && Allows(answer, runtime.Page.Address)
            && (method is "GET" or "HEAD" or "POST" || Names(answer.GetHeader("Access-Control-Allow-Methods"), method))
            && Array.TrueForAll(headers, header => s_simpleHeaders.Contains(header) || Names(answer.GetHeader("Access-Control-Allow-Headers"), header));
    }
}
