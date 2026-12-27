using System.Globalization;
using System.Text;

namespace TheSailOS.Core.Network.Remote;

/// <summary>What a browser asks for. Everything has a limit, because anybody may send it.</summary>
/// <param name="Method">Such as GET.</param>
/// <param name="Path">Without the part after the question mark.</param>
/// <param name="Headers">What stands before the contents. The case of the names does not matter.</param>
/// <param name="Body">The contents, for example of a form.</param>
internal sealed record HttpRequest(string Method, string Path, IReadOnlyDictionary<string, string> Headers, string Body)
{
    private const int MaximumHead = 16 * 1024;
    private const int MaximumBody = 8 * 1024;
    private const int MaximumHeaders = 100;

    public string this[string header] => Headers.GetValueOrDefault(header) ?? "";

    public bool WantsToStay => !this["Connection"].Contains("close", StringComparison.OrdinalIgnoreCase);

    /// <returns><see langword="null"/> if the browser has closed the connection.</returns>
    /// <exception cref="InvalidDataException">This is no request, or a too large one.</exception>
    public static HttpRequest? Read(Stream stream)
    {
        int left = MaximumHead;
        string? first = ReadLine(stream, ref left);
        if (string.IsNullOrEmpty(first))
        {
            return null;
        }

        string[] parts = first.Split(' ');
        if (parts.Length != 3 || !parts[1].StartsWith('/') || !parts[2].StartsWith("HTTP/1.", StringComparison.Ordinal))
        {
            throw new InvalidDataException("This is no request.");
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (ReadLine(stream, ref left) is { Length: > 0 } line)
        {
            int colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon <= 0 || headers.Count >= MaximumHeaders || !headers.TryAdd(line[..colon], line[(colon + 1)..].Trim()))
            {
                // The same header twice is how some attacks begin.
                throw new InvalidDataException("The headers make no sense.");
            }
        }

        if (headers.ContainsKey("Transfer-Encoding"))
        {
            throw new InvalidDataException("Contents in pieces are not accepted.");
        }

        string body = headers.TryGetValue("Content-Length", out string? length) ? ReadBody(stream, length) : "";
        return new HttpRequest(parts[0], parts[1].Split('?')[0], headers, body);
    }

    /// <summary>A field of a form, or an empty text.</summary>
    public string GetField(string name)
    {
        foreach (string part in Body.Split('&'))
        {
            int equals = part.IndexOf('=', StringComparison.Ordinal);
            if (equals > 0 && part.AsSpan(0, equals).SequenceEqual(name))
            {
                return Uri.UnescapeDataString(part[(equals + 1)..].Replace('+', ' '));
            }
        }

        return "";
    }

    public string? GetCookie(string name)
    {
        foreach (string part in this["Cookie"].Split(';', StringSplitOptions.TrimEntries))
        {
            if (part.StartsWith(name + "=", StringComparison.Ordinal))
            {
                return part[(name.Length + 1)..];
            }
        }

        return null;
    }

    private static string ReadBody(Stream stream, string length)
    {
        if (!int.TryParse(length, NumberStyles.None, CultureInfo.InvariantCulture, out int count) || count > MaximumBody)
        {
            throw new InvalidDataException("The contents are too large.");
        }

        byte[] bytes = new byte[count];
        stream.ReadExactly(bytes);
        return Encoding.UTF8.GetString(bytes);
    }

    private static string? ReadLine(Stream stream, ref int left)
    {
        var line = new StringBuilder();
        byte[] one = new byte[1];
        while (true)
        {
            if (stream.Read(one, 0, 1) == 0)
            {
                return line.Length == 0 ? null : throw new EndOfStreamException();
            }

            if (--left < 0)
            {
                throw new InvalidDataException("The headers are too long.");
            }

            if (one[0] == '\n')
            {
                return line.ToString().TrimEnd('\r');
            }

            line.Append((char)one[0]);
        }
    }
}
