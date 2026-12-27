using System.Net.Sockets;
using System.Text;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class TcpClientCommand : IShellCommand
{
    private const int MaximumWaitSeconds = 3600;
    private const int WriteTimeoutMilliseconds = 10_000;

    public string Name => "tcpclient";

    public string Summary => "Sends text to a TCP server and prints the answer";

    public string Usage => "tcpclient [-w seconds to wait for more, 2 by default] <name or address> <port> [text...]; without text it sends what is piped in";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "w", out CommandOptions? options)
            || options.Operands.Count < 2
            || !HostName.TryParsePort(options.Operands[1], out int port)
            || !options.TryGetCount('w', 2, out int seconds)
            || seconds > MaximumWaitSeconds)
        {
            return ExitCode.InvalidUsage;
        }

        string text = options.Operands.Count > 2
            ? string.Join(' ', options.Operands.Skip(2)) + "\n"
            : context.Input?.ReadToEnd() ?? "";

        using var client = new TcpClient();
        client.Connect(HostName.Resolve(options.Operands[0]), port);
        NetworkStream stream = client.GetStream();
        byte[] request = Encoding.UTF8.GetBytes(text);
        stream.WriteTimeout = WriteTimeoutMilliseconds;
        stream.Write(request, 0, request.Length);

        byte[] buffer = new byte[4096];
        long end = Environment.TickCount64 + (seconds * 1000L);
        while (Environment.TickCount64 < end)
        {
            context.Terminal.ThrowIfInterrupted();
            if (!client.Client.Poll(0, SelectMode.SelectRead))
            {
                Thread.Sleep(20);
                continue;
            }

            int count = stream.Read(buffer, 0, buffer.Length);
            if (count == 0)
            {
                break;
            }

            context.Output.Write(RemoteText.Decode(buffer.AsSpan(0, count)));
            end = Environment.TickCount64 + (seconds * 1000L);
        }

        return ExitCode.Success;
    }
}
