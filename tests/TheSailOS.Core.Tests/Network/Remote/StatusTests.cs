using System.Net;
using System.Net.Sockets;
using System.Text;
using TheSailOS.Core.Network;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Security;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Tests.Fakes;
using TheSailOS.Core.Tests.Shell;
using TheSailOS.Core.Tests.Users;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Tests.Network.Remote;

public sealed class StatusTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Page_WithoutLogin_TellsNothing()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        using HttpClient browser = CreateBrowser(harness);

        string page = await browser.GetStringAsync("/", Cancellation);
        Assert.Contains("name=\"password\"", page, StringComparison.Ordinal);
        Assert.DoesNotContain("scheduler", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/status", Cancellation)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/System/users.db", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Page_AfterLogin_ShowsTheSystemInTheLanguageOfTheBrowser()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        harness.Shell.System.Log.Write(TheSailOS.Core.Logging.EventLevel.Warning, "root", "<script>alert(1)</script>");
        using HttpClient browser = CreateBrowser(harness);
        browser.DefaultRequestHeaders.Add("Accept-Language", "ru-RU,ru;q=0.9,en;q=0.8");

        string page = await LogIn(browser, "root", TemporarySystem.AdminPassword);

        Assert.Contains("<h2>Службы</h2>", page, StringComparison.Ordinal);
        Assert.Contains("scheduler", page, StringComparison.Ordinal);
        Assert.Contains("&lt;script&gt;alert(1)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert", page, StringComparison.Ordinal);
        Assert.Contains("root, Web, 127.0.0.1", await browser.GetStringAsync("/status", Cancellation), StringComparison.Ordinal);

        await browser.PostAsync("/logout", null, Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/status", Cancellation)).StatusCode);
        Assert.Empty(harness.Access.Connections);
    }

    [Fact]
    public async Task Login_WithTheDefaultPassword_IsRefused()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        harness.Shell.System.Users.Add(new UserAccount
        {
            Name = DefaultAccount.Name,
            PasswordHash = new PasswordHasher(memoryKib: 64, iterations: 1).Hash(DefaultAccount.Password),
            Groups = [Identity.UsersGroup, Identity.AdministratorsGroup],
            PasswordChanged = DateTimeOffset.UnixEpoch,
        });
        Assert.NotNull(new SignInService(harness.Shell.System).SignIn(DefaultAccount.Name, DefaultAccount.Password).Session);
        using HttpClient browser = CreateBrowser(harness);

        await browser.PostAsync("/login", Form(DefaultAccount.Name, DefaultAccount.Password), Cancellation);

        Assert.Empty(harness.Access.Connections);
        Assert.Contains(harness.Shell.System.Log.ReadLast(5), line => line.Contains("default password", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Page_UserWhoIsNoAdministrator_SeesNoEvents()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        harness.Shell.System.Log.Write(TheSailOS.Core.Logging.EventLevel.Warning, "root", "a secret matter");
        using HttpClient browser = CreateBrowser(harness);

        string page = await LogIn(browser, "anna", TemporarySystem.AnnaPassword);

        Assert.Contains("scheduler", page, StringComparison.Ordinal);
        Assert.DoesNotContain("secret matter", page, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_Disconnected_AsksForThePasswordAgain()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        using HttpClient browser = CreateBrowser(harness);
        await LogIn(browser, "anna", TemporarySystem.AnnaPassword);

        Assert.True(harness.Access.Disconnect(harness.Shell.Session!.Identity, harness.Access.Connections[0].Id));

        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/status", Cancellation)).StatusCode);
    }

    [Fact]
    public async Task Login_FromAnotherPageOrWithAWrongPassword_IsRefused()
    {
        using var harness = new RemoteHarness(RemoteProtocol.Web);
        using HttpClient browser = CreateBrowser(harness);
        using var foreign = new HttpRequestMessage(HttpMethod.Post, "/login") { Content = Form("anna", TemporarySystem.AnnaPassword) };
        foreign.Headers.Add("Origin", "https://evil.example");

        Assert.Equal(HttpStatusCode.Forbidden, (await browser.SendAsync(foreign, Cancellation)).StatusCode);
        Assert.Empty(harness.Access.Attempts);
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/login", Form("anna", "wrong"), Cancellation)).StatusCode);
        Assert.Single(harness.Access.Attempts);
    }

    [Theory]
    [InlineData("GET / HTTP/1.1\r\nHost: a\r\nHost: b\r\n\r\n")]
    [InlineData("POST /login HTTP/1.1\r\nContent-Length: 99999999\r\n\r\n")]
    [InlineData("POST /login HTTP/1.1\r\nTransfer-Encoding: chunked\r\n\r\n")]
    [InlineData("nonsense\r\n\r\n")]
    [InlineData("GET http://elsewhere/ HTTP/1.1\r\n\r\n")]
    public void Read_StrangeRequest_IsRefused(string text)
    {
        using var stream = new MemoryStream(Encoding.ASCII.GetBytes(text));
        Assert.Throws<InvalidDataException>(() => HttpRequest.Read(stream));
        using var endless = new MemoryStream(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nA: " + new string('x', 100_000)));
        Assert.Throws<InvalidDataException>(() => HttpRequest.Read(endless));
    }

    [Fact]
    public void Servers_NewSystem_AreOffAndKeptAsTheyWereSwitched()
    {
        using var shell = new ShellHarness().LogInAs("root");
        shell.Runtime.Services.StartAll();
        Assert.All(shell.Runtime.RemoteServers, server => Assert.False(shell.Runtime.Services.IsRunning(server.Name)));
        Assert.True(shell.Runtime.Services.IsRunning("scheduler"));

        Assert.Equal(ExitCode.Denied, shell.LogInAs("anna").Execute("remote on telnet"));
        shell.Runtime.Services.SetEnabled("telnet", isEnabled: true);
        shell.Runtime.Services.SetEnabled("time", isEnabled: false);
        var later = new SystemRuntime(shell.System, new FakeProbe(), shell.Network, shell.Sound, shell.Keyboard, new FakeDisks());
        Assert.True(later.Services.IsEnabled("telnet"));
        Assert.False(later.Services.IsEnabled("ftp"));
        Assert.False(later.Services.IsEnabled("time"));
        foreach (string name in shell.Runtime.Services.Services.Select(static service => service.Name).Where(shell.Runtime.Services.IsRunning))
        {
            shell.Runtime.Services.Stop(name);
        }
    }

    [Theory]
    [InlineData("192.168.1.7", true)]
    [InlineData("10.0.2.2", true)]
    [InlineData("172.31.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("93.184.216.40", true)]
    public void IsLocal_Address_DependsOnTheNetwork(string address, bool expected)
    {
        var status = new NetworkStatus("nic0", null, IsLinkUp: true, IPAddress.Parse("93.184.216.34"), IPAddress.Parse("255.255.255.0"), null, []);
        Assert.Equal(expected, RemoteAccess.IsLocal(IPAddress.Parse(address), status));
        Assert.False(RemoteAccess.IsLocal(IPAddress.Parse("8.8.8.8"), status with { Mask = IPAddress.Any }));
    }

    [Fact]
    public void Certificate_IsKeptAndItsKeyIsForTheSystemOnly()
    {
        using var shell = new ShellHarness().LogInAs("anna");
        var first = new ServerCertificate(shell.System.Store, shell.System.Clock);
        first.Get();
        var second = new ServerCertificate(shell.System.Store, shell.System.Clock);
        second.Get();

        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.Equal(ExitCode.Denied, shell.Execute("cat /System/server.pem"));
    }

    private static HttpClient CreateBrowser(RemoteHarness harness)
    {
#pragma warning disable CA5400 // It has signed its certificate itself; the test compares nothing secret.
        var handler = new HttpClientHandler
        {
            CookieContainer = new CookieContainer(),
            ServerCertificateCustomValidationCallback = (_, certificate, _, _) =>
                certificate?.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256) == harness.Shell.Runtime.Certificate.Fingerprint!.Replace(":", "", StringComparison.Ordinal),
        };
#pragma warning restore CA5400
        return new HttpClient(handler) { BaseAddress = new Uri($"https://127.0.0.1:{harness.Port}"), Timeout = TimeSpan.FromSeconds(20) };
    }

    private static FormUrlEncodedContent Form(string name, string password) => new(new Dictionary<string, string> { ["name"] = name, ["password"] = password });

    private static async Task<string> LogIn(HttpClient browser, string name, string password)
    {
        HttpResponseMessage answer = await browser.PostAsync("/login", Form(name, password), Cancellation);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return await answer.Content.ReadAsStringAsync(Cancellation);
    }
}
