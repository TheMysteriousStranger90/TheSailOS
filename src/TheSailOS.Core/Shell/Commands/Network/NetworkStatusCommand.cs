using TheSailOS.Core.Network;

namespace TheSailOS.Core.Shell.Commands.Network;

public sealed class NetworkStatusCommand(SystemRuntime runtime) : IShellCommand
{
    public string Name => "netstatus";

    public IReadOnlyList<string> OtherNames => ["ifconfig"];

    public string Summary => "Shows the network card and the addresses";

    public string Usage => "netstatus";

    public int Execute(CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        NetworkStatus status = runtime.NetworkControl.GetStatus();
        Print(status, runtime.NetworkControl.GetCards(), context.Output);
        return status.Address is null ? ExitCode.Failure : ExitCode.Success;
    }

    internal static void Print(NetworkStatus status, IReadOnlyList<NetworkCard> cards, TextWriter output)
    {
        if (status.Device is null)
        {
            output.WriteLine("There is no network card.");
            return;
        }

        // Always ToString() for addresses: Cosmos does not replace the method an interpolated string would call,
        // so $"{address}" prints 0.0.0.0 in the kernel.
        output.WriteLine($"Card:        {status.Device} ({status.HardwareAddress}), {(status.IsLinkUp ? "connected" : "no cable")}");
        if (!status.IsLinkUp)
        {
            output.WriteLine("             In a virtual machine, connect its network adapter. In VMware, 'Bridged' works without the services that NAT needs.");
        }

        output.WriteLine($"Address:     {status.Address?.ToString() ?? "none"}");
        if (status.Address is not null)
        {
            output.WriteLine($"Mask:        {status.Mask?.ToString()}");
            output.WriteLine($"Gateway:     {status.Gateway?.ToString()}");
            output.WriteLine($"Name server: {(status.NameServers.Count == 0 ? "none" : string.Join(", ", status.NameServers.Select(static server => server.ToString())))}");
        }

        if (cards.FirstOrDefault(static card => card.IsUsed)?.LocalAddress6 is { } address6)
        {
            output.WriteLine($"IPv6:        {address6}, for the local network only");
        }

        for (int i = 0; cards.Count > 1 && i < cards.Count; i++)
        {
            output.WriteLine($"{(cards[i].IsUsed ? '*' : ' ')} {i + 1}  {cards[i].Name} ({cards[i].HardwareAddress}), {(cards[i].IsLinkUp ? "connected" : "no cable")}");
        }
    }
}
