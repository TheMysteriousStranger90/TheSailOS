using System.Net;
using System.Net.Sockets;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class TcpServerCommand : IShellCommand
{
    private const int MaximumClients = 16;
    private const int WriteTimeoutMilliseconds = 5_000;

    public string Name => "tcpserver";

    public string Summary => "Prints what TCP clients send and sends it back; Ctrl+C ends it";

    public string Usage => "tcpserver [-n end after this many clients] <port>";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CommandOptions.TryParse(context.Arguments, "", "n", out CommandOptions? options)
            || options.Operands.Count != 1
            || !HostName.TryParsePort(options.Operands[0], out int port)
            || !options.TryGetCount('n', int.MaxValue, out int remaining))
        {
            return ExitCode.InvalidUsage;
        }

        ServerPort.RequireAllowed(port, context.Session);
        var listener = new TcpListener(IPAddress.Any, port);
        var clients = new List<TcpClient>();
        try
        {
            listener.Start();
            context.Output.WriteLine($"Listening on port {port}");
            while (remaining > 0 || clients.Count > 0)
            {
                context.Terminal.ThrowIfInterrupted();
                bool isBusy = false;
                if (remaining > 0 && clients.Count < MaximumClients && listener.Pending())
                {
                    TcpClient added = listener.AcceptTcpClient();
                    added.GetStream().WriteTimeout = WriteTimeoutMilliseconds;
                    clients.Add(added);
                    remaining--;
                    isBusy = true;
                }

                for (int i = clients.Count - 1; i >= 0; i--)
                {
                    if (!Serve(clients[i], context, ref isBusy))
                    {
                        clients[i].Close();
                        clients.RemoveAt(i);
                    }
                }

                if (!isBusy)
                {
                    Thread.Sleep(20);
                }
            }
        }
        finally
        {
            clients.ForEach(client => client.Close());
            listener.Stop();
        }

        return ExitCode.Success;
    }

    /// <returns>False when the client has gone.</returns>
    private static bool Serve(TcpClient client, CommandContext context, ref bool isBusy)
    {
        try
        {
            NetworkStream stream = client.GetStream();
            bool isClosing = client.Client.Poll(0, SelectMode.SelectRead);
            if (!stream.DataAvailable && !isClosing)
            {
                return true;
            }

            byte[] buffer = new byte[4096];
            int count = stream.Read(buffer, 0, buffer.Length);
            if (count == 0)
            {
                return false;
            }

            isBusy = true;
            context.Output.Write(RemoteText.Decode(buffer.AsSpan(0, count)));
            stream.Write(buffer, 0, count);
            return true;
        }
        catch (Exception exception) when (exception is IOException or SocketException)
        {
            return false;
        }
    }
}
