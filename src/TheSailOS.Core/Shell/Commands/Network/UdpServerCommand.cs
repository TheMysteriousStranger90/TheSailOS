using System.Net;
using System.Net.Sockets;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class UdpServerCommand : IShellCommand
{
    public string Name => "udpserver";

    public string Summary => "Prints UDP messages and sends them back; Ctrl+C ends it";

    public string Usage => "udpserver [-n end after this many messages] [port, 8080 by default]";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int port = 8080;
        if (!CommandOptions.TryParse(context.Arguments, "", "n", out CommandOptions? options)
            || options.Operands.Count > 1
            || (options.Operands.Count == 1 && !HostName.TryParsePort(options.Operands[0], out port))
            || !options.TryGetCount('n', int.MaxValue, out int remaining))
        {
            return ExitCode.InvalidUsage;
        }

        ServerPort.RequireAllowed(port, context.Session);
        using var server = new UdpClient(port);
        context.Output.WriteLine($"Listening on port {port}");
        while (remaining > 0)
        {
            context.Terminal.ThrowIfInterrupted();
            if (server.Available == 0)
            {
                Thread.Sleep(20);
                continue;
            }

            var sender = new IPEndPoint(IPAddress.Any, 0);
            byte[] message = server.Receive(ref sender);
            context.Output.WriteLine($"{sender.Address.ToString()}: {RemoteText.Decode(message).TrimEnd('\n')}");
            server.Send(message, message.Length, sender);
            remaining--;
        }

        return ExitCode.Success;
    }
}
