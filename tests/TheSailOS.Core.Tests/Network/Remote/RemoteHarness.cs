using System.Net;
using System.Net.Sockets;
using TheSailOS.Core.Network.Remote;
using TheSailOS.Core.Tests.Shell;

namespace TheSailOS.Core.Tests.Network.Remote;

/// <summary>A system with one of its servers switched on, on a free port of this machine.</summary>
internal sealed class RemoteHarness : IDisposable
{
    public RemoteHarness(RemoteProtocol protocol, params (string Name, int Value)[] settings)
    {
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            Port = ((IPEndPoint)free.LocalEndpoint).Port;
        }

        Server = Shell.Runtime.RemoteServers.Single(server => server.Protocol == protocol);
        Shell.System.Settings.Set(Server.PortSetting, Port);
        foreach ((string name, int value) in settings)
        {
            Shell.System.Settings.Set(name, value);
        }

        Shell.Runtime.SwitchServer(Server, isOn: true);
        Wait(() => Server.Port == Port);
    }

    public ShellHarness Shell { get; } = new ShellHarness().LogInAs("root");

    public RemoteServer Server { get; }

    public int Port { get; }

    public RemoteAccess Access => Shell.Runtime.Remote;

    public static void Wait(Func<bool> condition) => Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(15)), "It did not happen in time.");

    public void Dispose()
    {
        if (Shell.Runtime.Services.IsRunning(Server.Name))
        {
            Shell.Runtime.Services.Stop(Server.Name);
        }

        Shell.Dispose();
    }
}
