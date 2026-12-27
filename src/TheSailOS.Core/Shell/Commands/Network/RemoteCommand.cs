using System.Globalization;
using TheSailOS.Core.Logging;
using TheSailOS.Core.Network.Remote;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class RemoteCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "remote";

    public string Summary => "Shows who is logged in from other machines, and switches the ways in";

    public string Usage => "remote, or remote on|off telnet|ftp|web|desktop, or remote end <number>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        switch (context.Arguments)
        {
            case []:
                Show(context);
                return ExitCode.Success;
            case ["on" or "off", var name] when runtime.RemoteServers.FirstOrDefault(server => server.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } server:
                Switch(context, server, isOn: context.Arguments[0] == "on");
                return ExitCode.Success;
            case ["end", var text] when int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int id):
                if (runtime.Remote.Disconnect(context.Session.Identity, id))
                {
                    return ExitCode.Success;
                }

                context.Error.WriteLine($"{Name}: there is no connection {id}");
                return ExitCode.Failure;
            default:
                return ExitCode.InvalidUsage;
        }
    }

    private void Show(CommandContext context)
    {
        string? address = runtime.NetworkControl.GetStatus().Address?.ToString();
        foreach (RemoteServer server in runtime.RemoteServers)
        {
            context.Output.WriteLine($"{server.Name,-8} {(server.Port > 0 ? $"on, {address ?? "no address"} port {server.Port}" : "off")}");
        }

        if (runtime.Certificate.Fingerprint is { } fingerprint)
        {
            context.Output.WriteLine($"Certificate SHA-256: {fingerprint}");
        }

        foreach (RemoteConnection connection in runtime.Remote.Connections)
        {
            context.Output.WriteLine($"{connection.Id,3}  {connection.UserName,-12} {connection.Protocol,-8} {connection.Address}");
        }
    }

    private void Switch(CommandContext context, RemoteServer server, bool isOn)
    {
        if (!context.Session.Identity.IsAdministrator)
        {
            throw new UnauthorizedAccessException("Only administrators open a way into the system.");
        }

        runtime.SwitchServer(server, isOn);
        runtime.System.Log.Write(EventLevel.Info, context.Session.UserName, $"Remote access with {server.Protocol} turned {(isOn ? "on" : "off")}");
        if (isOn && server.Protocol == RemoteProtocol.Telnet)
        {
            context.Error.WriteLine("Telnet does not encrypt anything, not even passwords. Use it only in a network where you trust everybody.");
        }
    }
}
