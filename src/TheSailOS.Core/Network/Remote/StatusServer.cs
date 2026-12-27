using System.Net;
using TheSailOS.Core.Users;

namespace TheSailOS.Core.Network.Remote;

/// <summary>A page that shows how the system is doing. It changes nothing.</summary>
public sealed class StatusServer(SystemRuntime runtime) : WebServer(runtime, RemoteProtocol.Web, "remote.web-port", "session")
{
    private readonly StatusReport _report = new(runtime);

    public override string Name => "web";

    public override string Description => "Shows the state of the system in a browser";

    private protected override RemoteConnection? Connect(UserAccount account, IPAddress address, string token) =>
        Access.Add(RemoteProtocol.Web, address, account.Name, () => Forget(token));

    private protected override WebServerAnswer? CreateAnswer(HttpRequest request, UserAccount? account, StatusTexts texts) => (request.Method, request.Path) switch
    {
        ("GET", "/status.js") => new WebServerAnswer(200, "text/javascript", StatusPage.Script),
        ("GET", "/") when account is not null => new WebServerAnswer(200, "text/html", StatusPage.Create(texts, _report.Create(account.Identity, texts))),
        ("GET", "/status") when account is null => new WebServerAnswer(401, "text/plain", "Log in"),
        ("GET", "/status") => new WebServerAnswer(200, "text/html", StatusPage.CreateState(texts, _report.Create(account.Identity, texts))),
        _ => null,
    };
}
