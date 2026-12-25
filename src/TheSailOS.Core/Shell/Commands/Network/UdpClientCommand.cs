using System.Net;
using System.Net.Sockets;
using System.Text;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class UdpClientCommand : IShellCommand
{
    public string Name => "udpclient";

    public string Summary => "Sends a UDP message and prints the answer";

    public string Usage => "udpclient [-w seconds to wait, 2 by default] <name or address> <port> <text...>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "w", out CommandOptions? options)
            || options.Operands.Count < 3
            || !HostName.TryParsePort(options.Operands[1], out int port)
            || !options.TryGetCount('w', 2, out int seconds)
            || seconds > 3600)
        {
            return ExitCode.InvalidUsage;
        }

        IPAddress address = HostName.Resolve(options.Operands[0]);
        byte[] message = Encoding.UTF8.GetBytes(string.Join(' ', options.Operands.Skip(2)));
        using var client = new UdpClient(LocalPort.Take());
        client.Send(message, message.Length, new IPEndPoint(address, port));

        bool isAnswered = false;
        long end = Environment.TickCount64 + (seconds * 1000L);
        while (!isAnswered && Environment.TickCount64 < end)
        {
            context.Terminal.ThrowIfInterrupted();
            if (client.Available == 0)
            {
                Thread.Sleep(20);
                continue;
            }

            var sender = new IPEndPoint(IPAddress.Any, 0);
            byte[] answer = client.Receive(ref sender);
            context.Output.WriteLine($"{sender.Address.ToString()}: {RemoteText.Decode(answer).TrimEnd('\n')}");
            isAnswered = true;
        }

        return isAnswered ? ExitCode.Success : ExitCode.Failure;
    }
}
