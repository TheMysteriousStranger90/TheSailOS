using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using TheSailOS.Core.Network.Web;
using TheSailOS.Core.Tests.Fakes;

namespace TheSailOS.Core.Tests.Network;

public sealed class WebLoaderTests : IDisposable
{
    private const int Limit = 1024 * 1024;

    private readonly WebServer _server = new();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public void Dispose() => _server.Dispose();

    [Fact]
    public void Open_Page_GivesItsContentsAndSaysNothingAboutTheUser()
    {
        _server.Add("/a.html", "<p>ahoy</p>", "Content-Type: text/html; charset=utf-8");

        using WebAnswer answer = WebLoader.Open(new WebQuery(_server["/a.html#place"]) { Languages = "ru, en;q=0.5" }, Cancellation);

        Assert.Equal("<p>ahoy</p>", Encoding.UTF8.GetString(answer.ReadAll(Limit, Cancellation)));
        Assert.Equal("text/html; charset=utf-8", answer.ContentType);
        string request = Assert.Single(_server.Requests);
        Assert.StartsWith("GET /a.html HTTP/1.1\n", request, StringComparison.Ordinal);
        Assert.Contains("Accept-Language: ru, en;q=0.5", request, StringComparison.Ordinal);
        Assert.DoesNotContain("Cookie", request, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Referer", request, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("gzip")]
    [InlineData("deflate")]
    public void Open_PackedPage_IsUnpacked(string encoding)
    {
        string text = string.Concat(Enumerable.Repeat("the wide sea ", 5000));
        using var packed = new MemoryStream();
        using (Stream packer = encoding == "gzip" ? new GZipStream(packed, CompressionMode.Compress) : new ZLibStream(packed, CompressionMode.Compress))
        {
            packer.Write(Encoding.UTF8.GetBytes(text));
        }

        _server.Add("/packed", packed.ToArray(), "Content-Encoding: " + encoding, "Transfer-Encoding: chunked");

        using WebAnswer answer = WebLoader.Open(new WebQuery(_server["/packed"]) { MayBePacked = true }, Cancellation);

        Assert.Equal(text, Encoding.UTF8.GetString(answer.ReadAll(Limit, Cancellation)));
    }

    [Fact]
    public void Open_ForwardedPage_TellsWhereItCameFrom()
    {
        _server.AddStatus("/old", "301 Moved Permanently", "Location: /new?a=1#b");
        _server.Add("/new?a=1", "here");
        _server.AddStatus("/round", "302 Found", "Location: /round");
        _server.AddStatus("/file", "302 Found", "Location: file:///C:/secret");

        using WebAnswer answer = WebLoader.Open(new WebQuery(_server["/old"]), Cancellation);

        Assert.Equal(_server["/new?a=1"], answer.Address);
        Assert.Equal(WebFailure.Broken, Fail(_server["/round"]).Failure);
        Assert.Equal(WebFailure.InvalidAddress, Fail(_server["/file"]).Failure);
    }

    [Fact]
    public void Open_ErrorOfTheServer_HasItsStatus()
    {
        WebFailedException failure = Fail(_server["/missing"]);

        Assert.Equal(WebFailure.Refused, failure.Failure);
        Assert.Equal(404, failure.Status);
    }

    [Fact]
    public void Open_NoServer_SaysWhy()
    {
        using var closed = new TcpListener(IPAddress.Loopback, 0);
        closed.Start();
        int port = ((IPEndPoint)closed.LocalEndpoint).Port;
        closed.Stop();

        Assert.Equal(WebFailure.NoConnection, Fail(new Uri($"http://127.0.0.1:{port}/")).Failure);
        Assert.Equal(WebFailure.UnknownServer, Fail(new Uri("http://this-name-does-not-exist.invalid/")).Failure);
    }

    [Fact]
    public void Open_UnknownCertificate_IsRefused()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using X509Certificate2 made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        // Windows cannot use a key for a server that lives in memory only.
        using X509Certificate2 certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
        using var server = new WebServer(certificate);
        server.Add("/", "secret");

        Assert.Equal(WebFailure.NotTrusted, Fail(server["/"]).Failure);
        Assert.Empty(server.Requests);
    }

    [Fact]
    public void ReadAll_BrokenOrTooLong_Fails()
    {
        _server.Add("/long", new byte[300_000]);
        _server.Add("/broken", new byte[300_000]);
        _server.BreakAfter("/broken", 100_000, times: 9);

        using (WebAnswer answer = WebLoader.Open(new WebQuery(_server["/long"]), Cancellation))
        {
            Assert.Equal(WebFailure.TooLarge, Assert.Throws<WebFailedException>(() => answer.ReadAll(200_000, Cancellation)).Failure);
        }

        using (WebAnswer answer = WebLoader.Open(new WebQuery(_server["/broken"]), Cancellation))
        {
            Assert.Equal(WebFailure.Broken, Assert.Throws<WebFailedException>(() => answer.ReadAll(Limit, Cancellation)).Failure);
        }
    }

    [Fact]
    public void Open_LongHeaders_AreRead()
    {
        // Wikipedia sends a line of 4566 characters.
        _server.Add("/wiki", "text", "Content-Security-Policy: " + new string('x', 9000), "X-Two: a", "X-Two: b");

        using WebAnswer answer = WebLoader.Open(new WebQuery(_server["/wiki"]), Cancellation);

        Assert.Equal(9000, answer.GetHeader("content-security-policy").Length);
        Assert.Equal("a, b", answer.GetHeader("X-Two"));
        Assert.Equal("text", Encoding.UTF8.GetString(answer.ReadAll(Limit, Cancellation)));
    }

    [Fact]
    public void Open_SecondPage_UsesTheSameConnection()
    {
        _server.Add("/1", "one");
        _server.Add("/2", "two", "Transfer-Encoding: chunked");
        _server.Add("/3", "three");
        foreach ((string path, string text) in new[] { ("/1", "one"), ("/2", "two"), ("/3", "three") })
        {
            using WebAnswer answer = WebLoader.Open(new WebQuery(_server[path]), Cancellation);
            Assert.Equal(text, Encoding.UTF8.GetString(answer.ReadAll(Limit, Cancellation)));
        }

        Assert.Equal(1, _server.Connections);
    }

    [Fact]
    public void Open_VersionWithALineBreak_AddsNoHeader()
    {
        _server.Add("/a", "0123456789");
        using WebAnswer answer = WebLoader.Open(new WebQuery(_server["/a"]) { Start = 3, Version = "x\r\nX-Evil: 1" }, Cancellation);

        Assert.DoesNotContain("Evil", Assert.Single(_server.Requests), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("example.com", "https://example.com/")]
    [InlineData(" example.com/a?b=c ", "https://example.com/a?b=c")]
    [InlineData("http://example.com:8080", "http://example.com:8080/")]
    [InlineData("localhost:8080/x", "https://localhost:8080/x")]
    [InlineData("10.0.2.2", "https://10.0.2.2/")]
    [InlineData("sailing boats", null)]
    [InlineData("boats", null)]
    [InlineData("ftp://example.com", null)]
    [InlineData("file:///etc/passwd", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData("https://bank.com@evil.com/", null)]
    [InlineData("", null)]
    public void TryParse_TypedAddress_IsUnderstoodOrRefused(string text, string? expected)
    {
        Assert.Equal(expected is not null, WebAddress.TryParse(text, out Uri? address));
        Assert.Equal(expected, address?.AbsoluteUri);
    }

    [Theory]
    [InlineData("https://a.org/files/boat.iso?x=1", "boat.iso")]
    [InlineData("https://a.org/", "a.org.html")]
    [InlineData("https://a.org/..%2F..%2FSystem%2Fusers.db", "users.db")]
    [InlineData("https://a.org/a%3Ab%0A.txt", "a_b_.txt")]
    [InlineData("https://a.org/%2E%2E", "a.org.html")]
    public void GetFileName_Address_NeverLeavesTheDirectory(string address, string expected)
    {
        Assert.Equal(expected, WebAddress.GetFileName(new Uri(address)));
    }

    private static WebFailedException Fail(Uri address) => Assert.Throws<WebFailedException>(() => WebLoader.Open(new WebQuery(address), Cancellation));
}
