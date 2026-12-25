using System.Net;
using System.Net.Sockets;
using System.Text;
using TheSailOS.Core.Shell;
using TheSailOS.Core.Shell.Commands.Network;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Network;

public sealed class NetworkTests : IDisposable
{
    private readonly ShellHarness _shell = new ShellHarness().LogInAs("root");

    public void Dispose() => _shell.Dispose();

    [Fact]
    public void Service_NewSystem_AsksForAnAddress()
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute("netstatus"));

        _shell.Runtime.Services.Start("network");

        Assert.True(SpinWait.SpinUntil(() => _shell.Runtime.Network.IsApplied, TimeSpan.FromSeconds(5)));
        Assert.Equal(ExitCode.Success, _shell.Execute("netstatus"));
        Assert.Contains("10.0.2.15", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(1, _shell.Network.Requests);
    }

    [Fact]
    public void Configure_FixedAddress_IsAppliedAndKept()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute("netconfig 192.168.1.69 255.255.255.0 192.168.1.254 1.1.1.1"));
        Assert.Contains("192.168.1.69", _shell.Output, StringComparison.Ordinal);
        Assert.Contains("1.1.1.1", _shell.Output, StringComparison.Ordinal);

        var later = new TheSailOS.Core.Network.NetworkService(_shell.Network, _shell.System.Store, _shell.System.Log);
        Assert.Equal(IPAddress.Parse("192.168.1.254"), later.Settings.Gateway);

        Assert.Equal(ExitCode.Success, _shell.Execute("netshutdown"));
        Assert.Null(_shell.Network.GetStatus().Address);
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("netconfig dhcp"));
    }

    [Theory]
    [InlineData("netconfig")]
    [InlineData("netconfig 192.168.1.69")]
    [InlineData("netconfig 192.168.1.300 255.255.255.0 192.168.1.1")]
    [InlineData("netconfig 1 2 3")]
    [InlineData("netconfig dhcp nonsense")]
    [InlineData("tcpserver 0")]
    [InlineData("tcpserver 70000")]
    [InlineData("tcpclient localhost")]
    public void Command_WrongArguments_ShowsItsUsage(string line)
    {
        Assert.Equal(ExitCode.InvalidUsage, _shell.Execute(line));
    }

    [Fact]
    public void Ping_CountsTheAnswers()
    {
        Assert.Equal(ExitCode.Success, _shell.Execute("ping -n 2 10.0.2.2"));
        Assert.EndsWith("2 of 2 answered\n", _shell.Output, StringComparison.Ordinal);
        Assert.Equal(ExitCode.Failure, _shell.Execute("ping -n 1 10.0.2.99"));
    }

    [Fact]
    public void Tcp_ServerInTheBackground_AnswersTheClient()
    {
        int port = FreePort();
        _shell.Execute($"tcpserver -n 2 {port} &");
        Assert.Equal(ExitCode.Success, ConnectWithRetries($"tcpclient -w 1 127.0.0.1 {port} hello there"));
        Assert.Equal("hello there\n", _shell.Output);
        Assert.Equal(ExitCode.Success, _shell.Execute($"seq 3 | tcpclient -w 1 127.0.0.1 {port}"));
        Assert.Equal("1\n2\n3\n", _shell.Output);

        Assert.Equal(ExitCode.Success, _shell.Execute("wait"));
        Assert.Equal($"Listening on port {port}\nhello there\n1\n2\n3\n", _shell.Output);
    }

    [Fact]
    public void Udp_ServerInTheBackground_AnswersTheClient()
    {
        int port = FreePort();
        _shell.Execute($"udpserver -n 1 {port} &");

        int exitCode = ConnectWithRetries($"udpclient 127.0.0.1 {port} ahoy");
        Assert.True(exitCode == ExitCode.Success, $"{exitCode}: {_shell.Error}");
        Assert.Equal("127.0.0.1: ahoy\n", _shell.Output);
        _shell.Execute("wait");
        Assert.Contains("127.0.0.1: ahoy\n", _shell.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Server_PortBelow1024_IsForAdministrators()
    {
        Assert.Equal(ExitCode.Denied, _shell.LogInAs("anna").Execute("tcpserver 80"));
        Assert.Equal(ExitCode.Denied, _shell.Execute("udpserver 53"));
    }

    [Fact]
    public void Client_NobodyListens_Fails()
    {
        Assert.Equal(ExitCode.Failure, _shell.Execute($"tcpclient 127.0.0.1 {FreePort()} hello"));
        Assert.Equal(ExitCode.Failure, _shell.Execute("dns this-name-does-not-exist.invalid"));
    }

    [Fact]
    public void RemoteText_ControlCharacters_AreLeftOut()
    {
        Assert.Equal("a[2Jb\tc\nпривет", RemoteText.Decode(Encoding.UTF8.GetBytes("a\u001b[2J\bb\tc\r\n\0привет")));
    }

    private int ConnectWithRetries(string line)
    {
        int exitCode = _shell.Execute(line);
        for (int i = 0; i < 10 && exitCode != ExitCode.Success; i++)
        {
            Thread.Sleep(100);
            exitCode = _shell.Execute(line);
        }

        return exitCode;
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
